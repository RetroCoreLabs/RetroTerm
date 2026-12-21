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
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Protocol;
using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Protocols.Net;
using RetroTerm.Core.Scripting;
using RetroTerm.Core.Session;
using RetroTerm.Ibm3270;
using RetroTerm.Mcp;
using Xunit;

namespace RetroTerm.Tests.Protocols
{
    /// <summary>
    /// The telnet keepalive per connection (PLAN item from the Vista TN3270 comparison,
    /// docs\VISTA-TN3270-ANALYSIS.md section 2.6): IAC NOP (RFC 854, bytes FF F1) every so many
    /// seconds while a Telnet or TN3270 connection is up, off by default. No test waits for the
    /// timer: each one calls TelnetKeepalive.TickAsync, which is exactly what the timer calls.
    /// </summary>
    public class TelnetKeepaliveTests
    {
        private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

        private static readonly byte[] IacNop = { 0xFF, 0xF1 };

        [Fact]
        public void TheLimitsAreOffOrTenSecondsToAnHour()
        {
            Assert.Null(TelnetKeepalive.CheckSeconds(0));
            Assert.Null(TelnetKeepalive.CheckSeconds(10));
            Assert.Null(TelnetKeepalive.CheckSeconds(240));
            Assert.Null(TelnetKeepalive.CheckSeconds(3600));
            Assert.Equal("keepalive must be 0 (off) or from 10 to 3600 seconds, not 9", TelnetKeepalive.CheckSeconds(9));
            Assert.Equal("keepalive must be 0 (off) or from 10 to 3600 seconds, not 3601", TelnetKeepalive.CheckSeconds(3601));
            Assert.Equal("keepalive must be 0 (off) or from 10 to 3600 seconds, not -1", TelnetKeepalive.CheckSeconds(-1));
        }

        [Fact]
        public async Task ATickWritesIacNopOnlyWhileRunning()
        {
            var written = new List<byte[]>();
            var keepalive = new TelnetKeepalive(60, bytes => { written.Add(bytes); return Task.CompletedTask; }, _ => { });

            // Not started: a tick writes nothing.
            await keepalive.TickAsync();
            Assert.Empty(written);

            keepalive.Start();
            Assert.True(keepalive.IsRunning);
            await keepalive.TickAsync();
            Assert.Single(written);
            Assert.Equal(IacNop, written[0]);

            keepalive.Stop();
            Assert.False(keepalive.IsRunning);
            await keepalive.TickAsync();
            Assert.Single(written);
            Assert.Equal(1, keepalive.NopsSent);
        }

        [Fact]
        public async Task OffNeverStartsAndNeverWrites()
        {
            var written = new List<byte[]>();
            var keepalive = new TelnetKeepalive(TelnetKeepalive.Off, bytes => { written.Add(bytes); return Task.CompletedTask; }, _ => { });

            keepalive.Start();
            await keepalive.TickAsync();

            Assert.False(keepalive.IsRunning);
            Assert.Empty(written);
        }

        [Fact]
        public async Task AFailedWriteStopsTheKeepaliveAndIsReported()
        {
            Exception? reported = null;
            var keepalive = new TelnetKeepalive(60, _ => throw new System.IO.IOException("line gone"), e => reported = e);
            keepalive.Start();

            await keepalive.TickAsync();

            Assert.False(keepalive.IsRunning);
            Assert.Equal("line gone", reported?.Message);
        }

        [Fact]
        public void AnIntervalOutsideTheLimitsIsRefusedWhenTheKeepaliveIsMade()
        {
            Assert.Throws<ArgumentOutOfRangeException>(() => new TelnetKeepalive(5, _ => Task.CompletedTask, _ => { }));
        }

        [Fact]
        public async Task TheTelnetConnectionSendsTheNopAndStopsOnDisconnectAndDispose()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            var connection = new TelnetConnection("127.0.0.1", port, useTls: false, acceptInvalidCertificate: false, keepaliveSeconds: 240);
            Task<Socket> accept = listener.AcceptSocketAsync(token).AsTask();
            Assert.False(connection.Keepalive.IsRunning);
            await connection.ConnectAsync(token);
            using Socket server = await accept.WaitAsync(Deadline, token);

            Assert.True(connection.Keepalive.IsRunning);
            Assert.Equal(240, connection.Keepalive.Seconds);
            await connection.Keepalive.TickAsync();
            await ReadUntilAsync(server, IacNop, token);

            await connection.DisconnectAsync();
            Assert.False(connection.Keepalive.IsRunning);

            // Connected again and then disposed: the timer is stopped by Dispose too.
            Task<Socket> accept2 = listener.AcceptSocketAsync(token).AsTask();
            await connection.ConnectAsync(token);
            using Socket server2 = await accept2.WaitAsync(Deadline, token);
            Assert.True(connection.Keepalive.IsRunning);
            connection.Dispose();
            Assert.False(connection.Keepalive.IsRunning);
        }

        [Fact]
        public async Task TheTn3270ConnectionSendsTheNopAndStopsWhenTheHostCloses()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            using var connection = new Tn3270Connection("127.0.0.1", port, Tn3270Protocol.DefaultTerminalType,
                associateLu: null, plainTn3270Only: false, useTls: false, acceptInvalidCertificate: false, keepaliveSeconds: 30);
            var gone = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            connection.StatusChanged += status =>
            {
                if (status == ConnectionStatus.Disconnected)
                {
                    gone.TrySetResult();
                }
            };
            Task<Socket> accept = listener.AcceptSocketAsync(token).AsTask();
            await connection.ConnectAsync(token);
            Socket server = await accept.WaitAsync(Deadline, token);

            Assert.True(connection.Keepalive.IsRunning);
            await connection.Keepalive.TickAsync();
            await ReadUntilAsync(server, IacNop, token);

            // The host closes the line: the connection goes down and the timer with it.
            server.Close();
            await gone.Task.WaitAsync(Deadline, token);
            Assert.False(connection.Keepalive.IsRunning);
        }

        [Fact]
        public async Task WithTheKeepaliveOffTheConnectionHasNoTimer()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            // The constructor without a keepalive is the one everything used before: off.
            using var connection = new Tn3270Connection("127.0.0.1", port, Tn3270Protocol.DefaultTerminalType,
                associateLu: null, plainTn3270Only: false, useTls: false, acceptInvalidCertificate: false);
            Task<Socket> accept = listener.AcceptSocketAsync(token).AsTask();
            await connection.ConnectAsync(token);
            using Socket server = await accept.WaitAsync(Deadline, token);

            Assert.False(connection.Keepalive.IsRunning);
            await connection.Keepalive.TickAsync();
            Assert.Equal(0, connection.Keepalive.NopsSent);
            await connection.DisconnectAsync();
        }

        [Fact]
        public async Task ConnSaveStoresTheKeepaliveTheConnectionIsBuiltWithItAndConnShowSaysIt()
        {
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermKeepalive-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                CancellationToken token = TestContext.Current.CancellationToken;
                var manager = new ConfigurationManager(path);
                var registry = new CommandRegistry();
                ConnectionCommands.RegisterAll(registry, manager);
                using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");

                var saved = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "mvs").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "3270")
                    .Set(Ibm3270ConnectionSettings.KeepaliveArgument, "240"), token);
                Assert.True(saved.Success, saved.Error);

                var reread = new ConfigurationManager(path);
                await reread.LoadAsync();
                HostConfiguration stored = ConnectionCommands.FindByName(reread, "mvs")!;
                Assert.Equal(240, stored.KeepaliveSeconds);
                using (IConnection built = ConnectionFactory.CreateConnection(stored.ToConnectionParameters()))
                {
                    Assert.Equal(240, Assert.IsType<Tn3270Connection>(built).Keepalive.Seconds);
                }

                var shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "mvs"), token);
                Assert.Contains("keepalive: a telnet NOP every 240 seconds", shown.Output, StringComparison.Ordinal);

                // Out of range: refused in plain words, and the stored value stays.
                var refused = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "mvs").Set(Ibm3270ConnectionSettings.KeepaliveArgument, "5"), token);
                Assert.False(refused.Success);
                Assert.Contains("keepalive must be 0 (off) or from 10 to 3600 seconds, not 5", refused.Error, StringComparison.Ordinal);
                Assert.Equal(240, ConnectionCommands.FindByName(manager, "mvs")!.KeepaliveSeconds);

                // 0 turns it off, and is stored as 0 (a chosen off) and must come back as 0 from the
                // file - not as "nothing stored", which is the default (also off since 21 December 2026).
                var off = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "mvs").Set(Ibm3270ConnectionSettings.KeepaliveArgument, "0"), token);
                Assert.True(off.Success, off.Error);
                Assert.Equal(0, ConnectionCommands.FindByName(manager, "mvs")!.KeepaliveSeconds);
                shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "mvs"), token);
                Assert.Contains("keepalive: off", shown.Output, StringComparison.Ordinal);
                var offReread = new ConfigurationManager(path);
                await offReread.LoadAsync();
                HostConfiguration offStored = ConnectionCommands.FindByName(offReread, "mvs")!;
                Assert.Equal(0, offStored.KeepaliveSeconds);
                using (IConnection built = ConnectionFactory.CreateConnection(offStored.ToConnectionParameters()))
                {
                    Assert.Equal(TelnetKeepalive.Off, Assert.IsType<Tn3270Connection>(built).Keepalive.Seconds);
                }
            }
            finally
            {
                if (System.IO.File.Exists(path))
                {
                    System.IO.File.Delete(path);
                }
            }
        }

        /// <summary>
        /// Ronny's decision of 21 December 2026, replacing the 240-second default of 30 November:
        /// the keepalive is OFF unless a connection chooses it, because the telnet on an ND machine
        /// (SINTRAN) does not like the NOPs. Holds for a new connection and for a saved one that
        /// never stored a keepalive.
        /// </summary>
        [Fact]
        public async Task ANewConnectionAndAnOldSavedOneWithoutTheSettingGetNoKeepalive()
        {
            Assert.Equal(TelnetKeepalive.Off, TelnetKeepalive.DefaultSeconds);
            Assert.Equal(TelnetKeepalive.Off, new ConnectionFactory.ConnectionParameters().KeepaliveSeconds);

            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermKeepaliveDefault-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                CancellationToken token = TestContext.Current.CancellationToken;

                // A new connection saved with no keepalive given: nothing stored, built with none.
                var manager = new ConfigurationManager(path);
                var registry = new CommandRegistry();
                ConnectionCommands.RegisterAll(registry, manager);
                using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.VT100Emulator(80, 24), "test");
                var saved = await registry.ExecuteAsync("CONNSAVE", session, new CommandArgs()
                    .Set("name", "new").Set("protocol", "tn3270").Set("host", "localhost").Set("port", "3270"), token);
                Assert.True(saved.Success, saved.Error);
                var shown = await registry.ExecuteAsync("CONNSHOW", session, new CommandArgs().Set("name", "new"), token);
                Assert.Contains("keepalive: off (the default)", shown.Output, StringComparison.Ordinal);

                // An old saved connection, as written before the keepalive existed: no such field.
                // (Null is not written to the file, so the saved entry has no keepalive field.)
                await manager.AddAsync(new HostConfiguration { Name = "old", Protocol = "Telnet", EmulatorType = "VT100", Host = "localhost", Port = 23 });
                var reread = new ConfigurationManager(path);
                await reread.LoadAsync();
                HostConfiguration oldStored = ConnectionCommands.FindByName(reread, "old")!;
                Assert.Null(oldStored.KeepaliveSeconds);
                using (IConnection built = ConnectionFactory.CreateConnection(oldStored.ToConnectionParameters()))
                {
                    Assert.Equal(TelnetKeepalive.Off, Assert.IsType<TelnetConnection>(built).Keepalive.Seconds);
                }

                using (IConnection built = ConnectionFactory.CreateConnection(ConnectionCommands.FindByName(reread, "new")!.ToConnectionParameters()))
                {
                    Assert.Equal(TelnetKeepalive.Off, Assert.IsType<Tn3270Connection>(built).Keepalive.Seconds);
                }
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
        public void ATelnetConnectionTakesTheKeepaliveFromConnectToo()
        {
            var parameters = new ConnectionFactory.ConnectionParameters
            {
                Protocol = ConnectionFactory.ProtocolType.Telnet,
                Host = "localhost",
                Port = 23,
                EmulatorType = "VT100",
            };
            var args = new CommandArgs().Set(Ibm3270ConnectionSettings.KeepaliveArgument, "60");
            Assert.Null(Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.Telnet, "VT100", out Ibm3270Choices choices));
            choices.ApplyTo(parameters);

            using IConnection built = ConnectionFactory.CreateConnection(parameters);

            Assert.Equal(60, Assert.IsType<TelnetConnection>(built).Keepalive.Seconds);
        }

        [Fact]
        public void TheKeepaliveIsRefusedOnAProtocolWithNoTelnet()
        {
            var args = new CommandArgs().Set(Ibm3270ConnectionSettings.KeepaliveArgument, "60");

            string? problem = Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.SSH, "VT100", out _);

            Assert.Equal("'keepalive' only applies with protocol=telnet or tn3270: it is a telnet NOP, and this connection has no telnet", problem);
        }

        [Fact]
        public async Task TerminalOpenRefusesABadKeepaliveBeforeConnecting()
        {
            string scripts = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermKeepaliveMcp-" + Guid.NewGuid().ToString("N"));
            string config = scripts + ".json";
            try
            {
                using var sessions = new InProcessSessionHost();
                var registry = new CommandRegistry();
                BuiltinCommands.RegisterAll(registry);
                var provider = new RetroTermToolProvider(sessions, registry, new ScriptLibrary(scripts), new ConfigurationManager(config));

                var args = new Dictionary<string, JsonElement>
                {
                    ["protocol"] = JsonSerializer.SerializeToElement("telnet"),
                    ["host"] = JsonSerializer.SerializeToElement("127.0.0.1"),
                    ["port"] = JsonSerializer.SerializeToElement(23),
                    ["keepalive"] = JsonSerializer.SerializeToElement(5),
                };
                CallToolResult result = await provider.CallToolAsync("terminal_open", args, TestContext.Current.CancellationToken);

                Assert.True(result.IsError);
                string text = Assert.IsType<TextContentBlock>(result.Content[0]).Text;
                Assert.Equal("terminal_open: keepalive must be 0 (off) or from 10 to 3600 seconds, not 5", text);
            }
            finally
            {
                if (System.IO.Directory.Exists(scripts))
                {
                    System.IO.Directory.Delete(scripts, recursive: true);
                }

                if (System.IO.File.Exists(config))
                {
                    System.IO.File.Delete(config);
                }
            }
        }

        // Reads from the host's socket until the expected bytes have arrived, anywhere in what
        // was read.
        private static async Task ReadUntilAsync(Socket socket, byte[] expected, CancellationToken token)
        {
            var seen = new List<byte>();
            byte[] buffer = new byte[256];
            while (true)
            {
                int n = await socket.ReceiveAsync(buffer, SocketFlags.None, token).AsTask().WaitAsync(Deadline, token);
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
    }
}
