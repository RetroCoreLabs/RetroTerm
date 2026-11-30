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

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The per-connection switch "plain TN3270 only, never TN3270E" (docs\PLAN.md, Phase 2): with it
    /// on, the host's DO TN3270E is answered WONT TN3270E ("The sender of this command refuses to
    /// send TN3270E information", RFC 2355 section 4), and the session goes on as plain TN3270
    /// (RFC 1576), as in the RFC's own example of a server and a traditional client (section 13.4:
    /// "Server: IAC DO TN3270E / Client: IAC WON'T TN3270E", then the terminal type and EOR). With
    /// it off, nothing changes: DO is answered WILL.
    /// </summary>
    public class PlainTn3270OnlyTests
    {
        private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

        private static readonly byte[] DoTn3270E = { 0xFF, 0xFD, 0x28 };
        private static readonly byte[] WillTn3270E = { 0xFF, 0xFB, 0x28 };
        private static readonly byte[] WontTn3270E = { 0xFF, 0xFC, 0x28 };

        // The TK5 handshake (TN3270-NEGOTIATION.md section 3), as Tn3270ProtocolTests feeds it.
        private static readonly byte[] PlainHandshake =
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
        public void WithTheSwitchOnDoTn3270EIsAnsweredWontAndPlainTn3270GoesOn()
        {
            var wire = new List<byte>();
            var records = new List<byte[]>();
            var errors = new List<string>();
            var p = new Tn3270Protocol(bytes => wire.AddRange(bytes.ToArray()), Tn3270Protocol.DefaultTerminalType, associateLu: null, plainTn3270Only: true);
            p.RecordReceived += r => records.Add(r.ToArray());
            p.ProtocolError += errors.Add;

            p.Feed(DoTn3270E);
            Assert.Equal(WontTn3270E, wire.ToArray());
            Assert.False(p.InTn3270E);

            // The same host then falls back to the plain handshake, and a record flows.
            p.Feed(PlainHandshake);
            Assert.True(p.In3270Mode);
            Assert.False(p.InTn3270E);
            Assert.Single(records);
            Assert.Empty(errors);
        }

        [Fact]
        public void WithTheSwitchOffDoTn3270EIsStillAnsweredWill()
        {
            var wire = new List<byte>();
            var p = new Tn3270Protocol(bytes => wire.AddRange(bytes.ToArray()), Tn3270Protocol.DefaultTerminalType, associateLu: null, plainTn3270Only: false);

            p.Feed(DoTn3270E);

            Assert.Equal(WillTn3270E, wire.ToArray());
            Assert.False(p.PlainTn3270Only);
        }

        [Fact]
        public void APrinterWithTheSwitchOnRefusesTn3270ETooAndStillPrintsPlain()
        {
            // A 3287 on plain TN3270 is what TK5 gives (Hercules has no TN3270E), so a printer
            // takes the switch as a display does.
            var wire = new List<byte>();
            var p = new Tn3270Protocol(bytes => wire.AddRange(bytes.ToArray()), Tn3270Protocol.PrinterDeviceType, associateLu: null, plainTn3270Only: true);

            p.Feed(DoTn3270E);

            Assert.Equal(WontTn3270E, wire.ToArray());
        }

        [Fact]
        public async Task TheConnectionSendsWontTn3270EOnTheWire()
        {
            // A real socket on 127.0.0.1 plays the host, so this checks that every new telnet
            // conversation the connection builds (CreateProtocol, on each connect) carries the
            // switch, not only the first protocol object.
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            CancellationToken token = TestContext.Current.CancellationToken;
            using var connection = new Tn3270Connection("127.0.0.1", port, Tn3270Protocol.DefaultTerminalType, associateLu: null, plainTn3270Only: true);

            for (int round = 0; round < 2; round++)
            {
                Task<Socket> accept = listener.AcceptSocketAsync(token).AsTask();
                await connection.ConnectAsync(token);
                using Socket host = await accept.WaitAsync(Deadline, token);
                await host.SendAsync(DoTn3270E, SocketFlags.None, token);

                byte[] answer = new byte[3];
                int got = 0;
                while (got < answer.Length)
                {
                    int n = await host.ReceiveAsync(answer.AsMemory(got), SocketFlags.None, token).AsTask().WaitAsync(Deadline, token);
                    Assert.True(n > 0, "the connection closed before it answered DO TN3270E");
                    got += n;
                }

                Assert.Equal(Convert.ToHexString(WontTn3270E), Convert.ToHexString(answer));
                await connection.DisconnectAsync();
            }
        }

        [Fact]
        public async Task ConnSaveStoresTheSwitchAndTheConnectionIsBuiltWithIt()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermPlainTn3270-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var manager = new ConfigurationManager(path);
                var registry = new CommandRegistry();
                ConnectionCommands.RegisterAll(registry, manager);
                using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
                var saved = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "plain").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "3270")
                    .Set(Ibm3270ConnectionSettings.PlainTn3270Argument, "true"), TestContext.Current.CancellationToken);
                Assert.True(saved.Success, saved.Error);

                var reread = new ConfigurationManager(path);
                await reread.LoadAsync();
                HostConfiguration stored = ConnectionCommands.FindByName(reread, "plain")!;
                Assert.True(stored.PlainTn3270Only);

                using IConnection built = ConnectionFactory.CreateConnection(stored.ToConnectionParameters());
                Assert.True(Assert.IsType<Tn3270Connection>(built).PlainTn3270Only);

                // CONNSHOW says it.
                var shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "plain"), TestContext.Current.CancellationToken);
                Assert.True(shown.Success, shown.Error);
                Assert.Contains("TN3270E: refused (plain TN3270 only)", shown.Output, StringComparison.Ordinal);

                // Turned off again, it is stored as no choice.
                var off = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "plain").Set(Ibm3270ConnectionSettings.PlainTn3270Argument, "false"), TestContext.Current.CancellationToken);
                Assert.True(off.Success, off.Error);
                Assert.Null(ConnectionCommands.FindByName(manager, "plain")!.PlainTn3270Only);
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
        public void TheSwitchIsRefusedOnAConnectionThatIsNotTn3270()
        {
            var args = new CommandArgs().Set(Ibm3270ConnectionSettings.PlainTn3270Argument, "true");

            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.Telnet, "VT100", out _);

            Assert.Equal("'plain_tn3270' only applies with protocol=tn3270", problem);
        }
    }
}
