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

using RetroTerm.Core.Protocols.Net;

using Xunit;

namespace RetroTerm.Tests.Protocols
{
    /// <summary>
    /// The order in which a telnet connection tells the server its terminal type, over a real
    /// loopback socket, and telnet commands that arrive split over two reads.
    /// </summary>
    /// <remarks>
    /// RFC 1091: "Terminal type information may not be sent spontaneously, but only in response to
    /// a request." The request is IAC SB TERMINAL-TYPE SEND IAC SE. The window size has its own
    /// test, AResizeSendsNawsOnlyAfterTheServerAskedAndAfterTheWill.
    /// </remarks>
    public class TelnetNegotiationOrderTests
    {
        private static readonly byte[] DoTerminalType = { 0xFF, 0xFD, 24 };
        private static readonly byte[] WillTerminalType = { 0xFF, 0xFB, 24 };
        private static readonly byte[] SendTerminalType = { 0xFF, 0xFA, 24, 1, 0xFF, 0xF0 };
        private static readonly byte[] IsVt220 = { 0xFF, 0xFA, 24, 0, (byte)'V', (byte)'T', (byte)'2', (byte)'2', (byte)'0', 0xFF, 0xF0 };

        // An option RetroTerm refuses. Its refusal is written after everything the bytes before it
        // caused, so reading up to it shows all of that and nothing has to be waited for by time.
        private static readonly byte[] DoLinemode = { 0xFF, 0xFD, 34 };
        private static readonly byte[] WontLinemode = { 0xFF, 0xFC, 34 };

        [Fact]
        public async Task TheTerminalTypeIsSentOnlyWhenTheServerRequestsIt()
        {
            await using Wire wire = await Wire.ConnectAsync();

            await wire.SendAsync(DoTerminalType, DoLinemode);
            Assert.Equal(Join(WillTerminalType, WontLinemode), await wire.ReadUpToAsync(WontLinemode));

            await wire.SendAsync(SendTerminalType, DoLinemode);
            Assert.Equal(Join(IsVt220, WontLinemode), await wire.ReadUpToAsync(WontLinemode));
        }

        [Fact]
        public async Task EveryRequestForTheTerminalTypeIsAnswered()
        {
            // RFC 1091: a server may ask again; the same name twice tells it the list has ended.
            await using Wire wire = await Wire.ConnectAsync();

            await wire.SendAsync(DoTerminalType, SendTerminalType, SendTerminalType, DoLinemode);

            Assert.Equal(Join(WillTerminalType, IsVt220, IsVt220, WontLinemode), await wire.ReadUpToAsync(WontLinemode));
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        [InlineData(3)]
        [InlineData(4)]
        [InlineData(5)]
        public async Task ARequestSplitOverTwoReadsIsAnsweredAndNothingOfItReachesTheScreen(int first)
        {
            await using Wire wire = await Wire.ConnectAsync();
            await wire.SendAsync(DoTerminalType);
            await wire.ReadUpToAsync(WillTerminalType);

            // "a" shows on the screen side when the first part has been read, so the second part is
            // certain to come in a read of its own.
            await wire.SendAsync(Join(new[] { (byte)'a' }, SendTerminalType[..first]));
            await wire.WaitForScreenAsync("a");
            await wire.SendAsync(Join(SendTerminalType[first..], new[] { (byte)'b' }), DoLinemode);

            Assert.Equal(Join(IsVt220, WontLinemode), await wire.ReadUpToAsync(WontLinemode));
            await wire.WaitForScreenAsync("ab");
        }

        [Theory]
        [InlineData(1)]
        [InlineData(2)]
        public async Task AnOptionSplitOverTwoReadsIsAnsweredAndNothingOfItReachesTheScreen(int first)
        {
            await using Wire wire = await Wire.ConnectAsync();

            await wire.SendAsync(Join(new[] { (byte)'a' }, DoTerminalType[..first]));
            await wire.WaitForScreenAsync("a");
            await wire.SendAsync(Join(DoTerminalType[first..], new[] { (byte)'b' }), DoLinemode);

            Assert.Equal(Join(WillTerminalType, WontLinemode), await wire.ReadUpToAsync(WontLinemode));
            await wire.WaitForScreenAsync("ab");
        }

        [Fact]
        public async Task ASubnegotiationThatNeverEndsDoesNotStopTheConnection()
        {
            await using Wire wire = await Wire.ConnectAsync();

            // Longer than the 8192-byte read buffer, with no IAC SE.
            byte[] endless = new byte[20000];
            Array.Fill(endless, (byte)'x');
            await wire.SendAsync(Join(new byte[] { 0xFF, 0xFA, 24 }, endless), DoLinemode);

            Assert.Equal(WontLinemode, await wire.ReadUpToAsync(WontLinemode));
        }

        private static byte[] Join(params byte[][] parts)
        {
            var all = new List<byte>();
            foreach (byte[] part in parts)
            {
                all.AddRange(part);
            }
            return all.ToArray();
        }

        // A connected TelnetConnection and the server's end of its socket. Every wait ends on the
        // bytes themselves; the ten seconds are only the limit for a test that fails.
        private sealed class Wire : IAsyncDisposable
        {
            private readonly CancellationTokenSource _deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
            private readonly StringBuilder _screen = new();
            private readonly SemaphoreSlim _screenChanged = new(0);
            private readonly TelnetConnection _connection;
            private readonly TcpClient _server;

            private Wire(TelnetConnection connection, TcpClient server)
            {
                _connection = connection;
                _server = server;
                _server.NoDelay = true;
                _deadline.CancelAfter(TimeSpan.FromSeconds(10));
                _connection.DataReceived += data =>
                {
                    lock (_screen)
                    {
                        _screen.Append(Encoding.Latin1.GetString(data.Span));
                    }
                    _screenChanged.Release();
                };
            }

            public static async Task<Wire> ConnectAsync()
            {
                using var listener = new TcpListener(IPAddress.Loopback, 0);
                listener.Start();
                var connection = new TelnetConnection("127.0.0.1", ((IPEndPoint)listener.LocalEndpoint).Port) { TerminalType = "VT220" };
                Task<TcpClient> accepting = listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken).AsTask();
                await connection.ConnectAsync(TestContext.Current.CancellationToken);
                return new Wire(connection, await accepting);
            }

            public async Task SendAsync(params byte[][] parts)
                => await _server.GetStream().WriteAsync(Join(parts), _deadline.Token);

            public async Task<byte[]> ReadUpToAsync(byte[] last)
            {
                var received = new List<byte>();
                var one = new byte[1];
                while (received.Count < last.Length || !received.GetRange(received.Count - last.Length, last.Length).ToArray().AsSpan().SequenceEqual(last))
                {
                    Assert.Equal(1, await _server.GetStream().ReadAsync(one, _deadline.Token));
                    received.Add(one[0]);
                }
                return received.ToArray();
            }

            public async Task WaitForScreenAsync(string text)
            {
                while (true)
                {
                    lock (_screen)
                    {
                        if (_screen.Length >= text.Length)
                        {
                            Assert.Equal(text, _screen.ToString());
                            return;
                        }
                    }
                    await _screenChanged.WaitAsync(_deadline.Token);
                }
            }

            public async ValueTask DisposeAsync()
            {
                await _connection.DisconnectAsync();
                _server.Dispose();
                _screenChanged.Dispose();
                _deadline.Dispose();
            }
        }
    }
}
