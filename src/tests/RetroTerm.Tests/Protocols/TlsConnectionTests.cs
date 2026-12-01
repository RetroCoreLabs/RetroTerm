//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Security;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Security.Cryptography.X509Certificates;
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
    /// Implicit TLS on a connection (Ronny, 30 November 2026): the connection is TLS from its
    /// first byte, as telnet on port 992 is, with the certificate checked unless the connection
    /// says to accept an invalid one (TlsTransport). A TLS host runs inside each test on
    /// 127.0.0.1, with a self-signed certificate made in memory when the test runs; nothing is
    /// read from or written to a certificate store or a file.
    /// </summary>
    /// <remarks>
    /// The certificate names 127.0.0.1 and localhost, so the only thing wrong with it is that
    /// no authority this computer trusts signed it. That is the case a person meets with a
    /// home-made TN3270 server, and it is the one the refusal message must explain.
    /// </remarks>
    public class TlsConnectionTests
    {
        private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

        private static readonly byte[] DoTn3270E = { 0xFF, 0xFD, 0x28 };
        private static readonly byte[] WontTn3270E = { 0xFF, 0xFC, 0x28 };

        // The TK5 handshake (docs\spec\IBM3270\TN3270-NEGOTIATION.md section 3) and one
        // Erase/Write record: WCC X'42', SBA row 1 column 1, a start field, then "He" in EBCDIC
        // (C8 85). The same bytes PlainTn3270OnlyTests feeds.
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
        public async Task AnUntrustedCertificateIsRefusedWithThePlainReasonAndTheFingerprint()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            await using var host = new TlsTestHost();
            using var connection = new Tn3270Connection("127.0.0.1", host.Port, Tn3270Protocol.DefaultTerminalType,
                associateLu: null, plainTn3270Only: false, useTls: true, acceptInvalidCertificate: false);
            Task<SslStream?> serverSide = host.AcceptAsync(token);

            TlsConnectException refused = await Assert.ThrowsAsync<TlsConnectException>(() => connection.ConnectAsync(token));

            Assert.Equal(
                "TLS to 127.0.0.1:" + host.Port + ": the host's certificate was refused because it is self-signed, or signed by an authority "
                + "this computer does not trust. SHA-256 fingerprint " + host.Fingerprint
                + ". If you know this is the right host, tick \"Accept an invalid certificate\" (tls_accept_invalid=true) to connect anyway",
                refused.Message);
            Assert.Equal(ConnectionStatus.Error, connection.Status);
            Assert.Null(connection.Tls);

            // The host saw the connection end without a byte of telnet.
            await AssertEndedWithoutDataAsync(await serverSide.WaitAsync(Deadline, token), token);
        }

        [Fact]
        public async Task TheTelnetConnectionRefusesTheSameCertificateWithTheSameWords()
        {
            // One rule for both connections: TlsTransport.
            CancellationToken token = TestContext.Current.CancellationToken;
            await using var host = new TlsTestHost();
            using var connection = new TelnetConnection("127.0.0.1", host.Port, useTls: true, acceptInvalidCertificate: false);
            Task<SslStream?> serverSide = host.AcceptAsync(token);

            TlsConnectException refused = await Assert.ThrowsAsync<TlsConnectException>(() => connection.ConnectAsync(token));

            Assert.Contains("it is self-signed, or signed by an authority this computer does not trust", refused.Message, StringComparison.Ordinal);
            Assert.Contains(host.Fingerprint, refused.Message, StringComparison.Ordinal);
            await AssertEndedWithoutDataAsync(await serverSide.WaitAsync(Deadline, token), token);
        }

        [Fact]
        public async Task WithAcceptInvalidTheConnectionIsMadeAndSaysWhyTheCertificateFailed()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            await using var host = new TlsTestHost();
            using var connection = new Tn3270Connection("127.0.0.1", host.Port, Tn3270Protocol.DefaultTerminalType,
                associateLu: null, plainTn3270Only: false, useTls: true, acceptInvalidCertificate: true);
            Task<SslStream?> serverSide = host.AcceptAsync(token);

            await connection.ConnectAsync(token);
            await using SslStream? server = await serverSide.WaitAsync(Deadline, token);
            Assert.NotNull(server);

            TlsSessionInfo? tls = connection.Tls;
            Assert.NotNull(tls);
            Assert.False(tls!.Verified);
            Assert.Equal("it is self-signed, or signed by an authority this computer does not trust", tls.Problem);
            Assert.Equal(host.Fingerprint, tls.Fingerprint);
            Assert.Equal("CN=RetroTerm TLS test", tls.Subject);
            Assert.StartsWith("TLS 1.", tls.Protocol, StringComparison.Ordinal);
            Assert.Equal("TLS (not trusted)", TlsTransport.StatusMark(connection));
            Assert.Equal("127.0.0.1 | TLS (not trusted) | IBM-3278-2", TlsTransport.ConnectionInfoText("127.0.0.1", "IBM-3278-2", connection));

            await connection.DisconnectAsync();
            Assert.Null(connection.Tls);
        }

        [Fact]
        public async Task TelnetNegotiationRunsInsideTlsAndTheRecordReachesThe3270Screen()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            await using var host = new TlsTestHost();
            var emulator = new Ibm3270Emulator();
            using var session = new TerminalSession(emulator, "tls");
            var connection = new Tn3270Connection("127.0.0.1", host.Port, Tn3270Protocol.DefaultTerminalType,
                associateLu: null, plainTn3270Only: false, useTls: true, acceptInvalidCertificate: true);
            Task<SslStream?> serverSide = host.AcceptAsync(token);

            await session.ConnectAsync(connection, token);
            await using SslStream server = (await serverSide.WaitAsync(Deadline, token))!;

            // Subscribed after the session's own handler, so when this fires the session has
            // already posted the record to its pump, and FlushAsync waits for it to be drawn.
            var recordArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            connection.DataReceived += _ => recordArrived.TrySetResult();

            await server.WriteAsync(PlainHandshakeAndScreen, token);

            // The terminal type answer came back through TLS: IAC SB TERMINAL-TYPE IS
            // "IBM-3278-2-E" IAC SE (RFC 1091), after its WILL.
            byte[] terminalType = System.Text.Encoding.ASCII.GetBytes(Tn3270Protocol.DefaultTerminalType);
            var expectedAnswer = new List<byte> { 0xFF, 0xFA, 0x18, 0x00 };
            expectedAnswer.AddRange(terminalType);
            expectedAnswer.Add(0xFF);
            expectedAnswer.Add(0xF0);
            await ReadUntilAsync(server, expectedAnswer.ToArray(), token);

            await recordArrived.Task.WaitAsync(Deadline, token);
            await session.FlushAsync();
            ScreenSnapshot screen = await session.ReadScreenAsync(true);

            Assert.StartsWith(" He", screen.Text, StringComparison.Ordinal);
            Assert.True(connection.Tls != null && !connection.Tls.Verified);

            // STATUS says TLS, the fingerprint and why the certificate failed the check.
            var registry = new CommandRegistry();
            BuiltinCommands.RegisterAll(registry);
            var status = await registry.ExecuteAsync("STATUS", session, new CommandArgs(), token);
            Assert.True(status.Success, status.Error);
            Assert.Contains("tls: TLS 1.", status.Output, StringComparison.Ordinal);
            Assert.Contains("certificate NOT trusted, accepted anyway because it is self-signed", status.Output, StringComparison.Ordinal);
            Assert.Contains("SHA-256 fingerprint " + host.Fingerprint, status.Output, StringComparison.Ordinal);

            await session.DisconnectAsync();
        }

        [Fact]
        public async Task TlsTogetherWithPlainTn3270RefusesTn3270EInsideTls()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            await using var host = new TlsTestHost();
            using var connection = new Tn3270Connection("127.0.0.1", host.Port, Tn3270Protocol.DefaultTerminalType,
                associateLu: null, plainTn3270Only: true, useTls: true, acceptInvalidCertificate: true);
            var records = new List<byte[]>();
            var recordArrived = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            connection.DataReceived += r =>
            {
                lock (records)
                {
                    records.Add(r.ToArray());
                }

                recordArrived.TrySetResult();
            };
            Task<SslStream?> serverSide = host.AcceptAsync(token);

            await connection.ConnectAsync(token);
            await using SslStream server = (await serverSide.WaitAsync(Deadline, token))!;

            await server.WriteAsync(DoTn3270E, token);
            await ReadUntilAsync(server, WontTn3270E, token);

            // The host falls back to plain TN3270, as RFC 2355 section 13.4 shows, and a record flows.
            await server.WriteAsync(PlainHandshakeAndScreen, token);
            await recordArrived.Task.WaitAsync(Deadline, token);

            Assert.False(connection.InTn3270E);
            lock (records)
            {
                Assert.Single(records);
                Assert.Equal(new byte[] { 0xF5, 0x42, 0x11, 0x40, 0x40, 0x1D, 0x60, 0xC8, 0x85 }, records[0]);
            }

            await connection.DisconnectAsync();
        }

        [Fact]
        public async Task APlainHostOnATlsConnectionFailsWithAMessageThatSaysSo()
        {
            // A person ticking TLS against a telnet port that is not TLS: the handshake fails, and
            // the message says to check the port rather than only SslStream's own words.
            CancellationToken token = TestContext.Current.CancellationToken;
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            using var connection = new Tn3270Connection("127.0.0.1", port, Tn3270Protocol.DefaultTerminalType,
                associateLu: null, plainTn3270Only: false, useTls: true, acceptInvalidCertificate: false);
            Task<Socket> accept = listener.AcceptSocketAsync(token).AsTask();

            Task connect = connection.ConnectAsync(token);
            using (Socket plainHost = await accept.WaitAsync(Deadline, token))
            {
                // What TK5 sends first: DO TERMINAL-TYPE, then it closes on the garbage it gets.
                await plainHost.SendAsync(new byte[] { 0xFF, 0xFD, 0x18 }, SocketFlags.None, token);
                plainHost.Shutdown(SocketShutdown.Both);
            }

            TlsConnectException failed = await Assert.ThrowsAsync<TlsConnectException>(() => connect);
            Assert.StartsWith("TLS to 127.0.0.1:" + port + " failed: ", failed.Message, StringComparison.Ordinal);
            Assert.EndsWith("(is the host speaking TLS on this port? A telnet port such as 23 or 3270 normally is not)", failed.Message, StringComparison.Ordinal);
        }

        [Fact]
        public async Task ConnSaveStoresTlsAndTheConnectionIsBuiltWithItAndConnShowSaysIt()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermTls-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                CancellationToken token = TestContext.Current.CancellationToken;
                var manager = new ConfigurationManager(path);
                var registry = new CommandRegistry();
                ConnectionCommands.RegisterAll(registry, manager);
                using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
                var saved = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "secure").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "992")
                    .Set(Ibm3270ConnectionSettings.TlsArgument, "true")
                    .Set(Ibm3270ConnectionSettings.TlsAcceptInvalidArgument, "true"), token);
                Assert.True(saved.Success, saved.Error);

                var reread = new ConfigurationManager(path);
                await reread.LoadAsync();
                HostConfiguration stored = ConnectionCommands.FindByName(reread, "secure")!;
                Assert.True(stored.UseTls);
                Assert.True(stored.TlsAcceptInvalidCertificate);

                using (IConnection built = ConnectionFactory.CreateConnection(stored.ToConnectionParameters()))
                {
                    var tn3270 = Assert.IsType<Tn3270Connection>(built);
                    Assert.True(tn3270.UseTls);
                    Assert.True(tn3270.AcceptInvalidCertificate);
                }

                var shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "secure"), token);
                Assert.True(shown.Success, shown.Error);
                Assert.Contains("TLS: yes, and a certificate that fails the check is accepted (self-signed, expired or another name)", shown.Output, StringComparison.Ordinal);

                // Accepting turned off: the certificate is checked again, and CONNSHOW says so.
                var strict = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "secure").Set(Ibm3270ConnectionSettings.TlsAcceptInvalidArgument, "false"), token);
                Assert.True(strict.Success, strict.Error);
                Assert.Null(ConnectionCommands.FindByName(manager, "secure")!.TlsAcceptInvalidCertificate);
                shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "secure"), token);
                Assert.Contains("TLS: yes, the certificate is checked", shown.Output, StringComparison.Ordinal);

                // TLS off: stored as no choice, and the connection built is plain.
                var off = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "secure").Set(Ibm3270ConnectionSettings.TlsArgument, "false"), token);
                Assert.True(off.Success, off.Error);
                HostConfiguration plain = ConnectionCommands.FindByName(manager, "secure")!;
                Assert.Null(plain.UseTls);
                using (IConnection built = ConnectionFactory.CreateConnection(plain.ToConnectionParameters()))
                {
                    Assert.False(Assert.IsType<Tn3270Connection>(built).UseTls);
                }

                shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "secure"), token);
                Assert.Contains("TLS: no (a plain connection)", shown.Output, StringComparison.Ordinal);
            }
            finally
            {
                if (System.IO.File.Exists(path))
                {
                    System.IO.File.Delete(path);
                }
            }
        }

        [Fact]
        public void ATelnetConnectionTakesTlsFromTheParametersToo()
        {
            var parameters = new ConnectionFactory.ConnectionParameters
            {
                Protocol = ConnectionFactory.ProtocolType.Telnet,
                Host = "localhost",
                Port = 992,
                EmulatorType = "VT100",
            };
            var args = new CommandArgs().Set(Ibm3270ConnectionSettings.TlsArgument, "true");
            Assert.Null(Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.Telnet, "VT100", out Ibm3270Choices choices));
            choices.ApplyTo(parameters);

            using IConnection built = ConnectionFactory.CreateConnection(parameters);

            var telnet = Assert.IsType<TelnetConnection>(built);
            Assert.True(telnet.UseTls);
            Assert.False(telnet.AcceptInvalidCertificate);
        }

        [Fact]
        public void TlsIsRefusedOnAProtocolThatHasNoTelnetBelowIt()
        {
            var args = new CommandArgs().Set(Ibm3270ConnectionSettings.TlsArgument, "true");

            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.SSH, "VT100", out _);

            Assert.Equal("'tls' only applies with protocol=telnet or tn3270", problem);
        }

        [Fact]
        public async Task TheKeepaliveNopGoesOutInsideTlsOnBothConnections()
        {
            // The NOP is written through each connection's one write path, so on a TLS stream it
            // arrives as TLS data like everything else (TelnetKeepalive).
            CancellationToken token = TestContext.Current.CancellationToken;
            await using var host = new TlsTestHost();

            using (var tn3270 = new Tn3270Connection("127.0.0.1", host.Port, Tn3270Protocol.DefaultTerminalType,
                associateLu: null, plainTn3270Only: false, useTls: true, acceptInvalidCertificate: true, keepaliveSeconds: 60))
            {
                Task<SslStream?> serverSide = host.AcceptAsync(token);
                await tn3270.ConnectAsync(token);
                await using SslStream server = (await serverSide.WaitAsync(Deadline, token))!;
                await tn3270.Keepalive.TickAsync();
                await ReadUntilAsync(server, new byte[] { 0xFF, 0xF1 }, token);
                await tn3270.DisconnectAsync();
            }

            using (var telnet = new TelnetConnection("127.0.0.1", host.Port, useTls: true, acceptInvalidCertificate: true, keepaliveSeconds: 60))
            {
                Task<SslStream?> serverSide = host.AcceptAsync(token);
                await telnet.ConnectAsync(token);
                await using SslStream server = (await serverSide.WaitAsync(Deadline, token))!;
                await telnet.Keepalive.TickAsync();
                await ReadUntilAsync(server, new byte[] { 0xFF, 0xF1 }, token);
                await telnet.DisconnectAsync();
            }
        }

        [Fact]
        public void AcceptInvalidIsRefusedTogetherWithTlsOff()
        {
            var args = new CommandArgs()
                .Set(Ibm3270ConnectionSettings.TlsArgument, "false")
                .Set(Ibm3270ConnectionSettings.TlsAcceptInvalidArgument, "true");

            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.TN3270, "IBM-3278-2", out _);

            Assert.Equal("'tls_accept_invalid' needs tls=on or tls=starttls: there is no certificate on a plain connection", problem);
        }

        // After a refused certificate the host's side must see the connection end with nothing
        // read. With TLS 1.2 the host's own handshake fails (null here); with TLS 1.3 the host
        // finishes its half before the client checks the certificate, so it gets a stream and
        // then the client's alert or close.
        private static async Task AssertEndedWithoutDataAsync(SslStream? server, CancellationToken token)
        {
            if (server == null)
            {
                return;
            }

            byte[] buffer = new byte[64];
            try
            {
                int n = await server.ReadAsync(buffer, token).AsTask().WaitAsync(Deadline, token);
                Assert.Equal(0, n);
            }
            catch (Exception e) when (e is System.IO.IOException || e is System.Security.Authentication.AuthenticationException)
            {
                // The client's alert, reported as an error: also an end with nothing read.
            }
        }

        // Reads from the stream until the expected bytes have arrived, anywhere in what was
        // read: the client's answers to the options that follow (BINARY, EOR) can come in the
        // same read, after them. StartTlsConnectionTests uses it too.
        internal static async Task ReadUntilAsync(System.IO.Stream stream, byte[] expected, CancellationToken token)
        {
            var seen = new List<byte>();
            byte[] buffer = new byte[256];
            while (true)
            {
                int n = await stream.ReadAsync(buffer, token).AsTask().WaitAsync(Deadline, token);
                Assert.True(n > 0, "the connection closed before it sent " + Convert.ToHexString(expected) + "; got " + Convert.ToHexString(seen.ToArray()));
                for (int i = 0; i < n; i++)
                {
                    seen.Add(buffer[i]);
                }

                for (int start = 0; start + expected.Length <= seen.Count; start++)
                {
                    bool match = true;
                    for (int i = 0; i < expected.Length; i++)
                    {
                        if (seen[start + i] != expected[i])
                        {
                            match = false;
                            break;
                        }
                    }

                    if (match)
                    {
                        return;
                    }
                }
            }
        }

        /// <summary>
        /// A TLS host on 127.0.0.1 with a self-signed certificate made in memory for this test.
        /// StartTlsConnectionTests uses it too, accepting in plain and switching on its own.
        /// </summary>
        internal sealed class TlsTestHost : IAsyncDisposable
        {
            private readonly TcpListener _listener;
            private readonly X509Certificate2 _certificate;
            private readonly List<IDisposable> _accepted = new List<IDisposable>();

            public TlsTestHost()
            {
                _certificate = MakeCertificate();
                Fingerprint = Convert.ToHexString(SHA256.HashData(_certificate.RawData));
                Fingerprint = string.Join(":", SplitPairs(Fingerprint));
                _listener = new TcpListener(IPAddress.Loopback, 0);
                _listener.Start();
                Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
            }

            public int Port { get; }

            // Worked out here from the certificate's bytes, independently of TlsTransport.
            public string Fingerprint { get; }

            // Accepts one connection and runs the server side of the handshake. Null when the
            // client gave up on the handshake (a refused certificate).
            public async Task<SslStream?> AcceptAsync(CancellationToken token)
            {
                Socket socket = await _listener.AcceptSocketAsync(token);
                var ssl = new SslStream(new NetworkStream(socket, ownsSocket: true), leaveInnerStreamOpen: false);
                lock (_accepted)
                {
                    _accepted.Add(ssl);
                }

                try
                {
                    await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                    {
                        ServerCertificate = _certificate,
                        ClientCertificateRequired = false,
                    }, token);
                    return ssl;
                }
                catch (Exception e) when (e is System.Security.Authentication.AuthenticationException || e is System.IO.IOException)
                {
                    return null;
                }
            }

            // Accepts one connection and leaves it plain, for a host that does telnet STARTTLS:
            // the test reads and writes the telnet bytes, then calls SwitchToTlsAsync.
            public async Task<System.IO.Stream> AcceptPlainAsync(CancellationToken token)
            {
                Socket socket = await _listener.AcceptSocketAsync(token);
                var plain = new NetworkStream(socket, ownsSocket: true);
                lock (_accepted)
                {
                    _accepted.Add(plain);
                }

                return plain;
            }

            // Runs the server side of the TLS handshake on a connection accepted plain. Null when
            // the client gave up on the handshake (a refused certificate).
            public async Task<SslStream?> SwitchToTlsAsync(System.IO.Stream plain, CancellationToken token)
            {
                var ssl = new SslStream(plain, leaveInnerStreamOpen: false);
                lock (_accepted)
                {
                    _accepted.Add(ssl);
                }

                try
                {
                    await ssl.AuthenticateAsServerAsync(new SslServerAuthenticationOptions
                    {
                        ServerCertificate = _certificate,
                        ClientCertificateRequired = false,
                    }, token);
                    return ssl;
                }
                catch (Exception e) when (e is System.Security.Authentication.AuthenticationException || e is System.IO.IOException)
                {
                    return null;
                }
            }

            public ValueTask DisposeAsync()
            {
                _listener.Stop();
                lock (_accepted)
                {
                    for (int i = 0; i < _accepted.Count; i++)
                    {
                        _accepted[i].Dispose();
                    }
                }

                _certificate.Dispose();
                return ValueTask.CompletedTask;
            }

            private static X509Certificate2 MakeCertificate()
            {
                using ECDsa key = ECDsa.Create(ECCurve.NamedCurves.nistP256);
                var request = new CertificateRequest("CN=RetroTerm TLS test", key, HashAlgorithmName.SHA256);
                var names = new SubjectAlternativeNameBuilder();
                names.AddIpAddress(IPAddress.Loopback);
                names.AddDnsName("localhost");
                request.CertificateExtensions.Add(names.Build());

                // Server authentication (RFC 5280 4.2.1.12, id-kp-serverAuth).
                request.CertificateExtensions.Add(new X509EnhancedKeyUsageExtension(
                    new OidCollection { new Oid("1.3.6.1.5.5.7.3.1") }, critical: false));
                DateTimeOffset now = DateTimeOffset.UtcNow;
                using X509Certificate2 made = request.CreateSelfSigned(now.AddDays(-1), now.AddDays(1));

                // Windows' TLS (SChannel) will not serve a certificate whose key exists only in
                // memory; going through PKCS#12 once gives it a key it can use.
                return X509CertificateLoader.LoadPkcs12(made.Export(X509ContentType.Pkcs12), password: null);
            }

            private static string[] SplitPairs(string hex)
            {
                var pairs = new string[hex.Length / 2];
                for (int i = 0; i < pairs.Length; i++)
                {
                    pairs[i] = hex.Substring(i * 2, 2);
                }

                return pairs;
            }
        }
    }
}
