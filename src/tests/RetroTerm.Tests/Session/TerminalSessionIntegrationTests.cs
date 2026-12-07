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
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.Session;

// These tests check that a TDV emulator's replies reach the host. They used a TDV 2200 until
// 7 December 2026, when the TDV 2200 stopped answering CSI c, ESC Z and CSI 5 n because its
// firmware does not (shared TDV 2200 spec; Ronny's decision). The TDV 2215 still answers
// through the same TDV reply path, so it stands in as the terminal under test here.
/// <summary>
/// Integration tests that actually connect to TestServer to verify end-to-end query/response flow
/// These tests require TestServer to be running on localhost:8080
/// </summary>
public class TerminalSessionIntegrationTests : IDisposable
{
    private TcpListener? _testServer;
    private TcpClient? _serverClient;
    private NetworkStream? _serverStream;
    private readonly ManualResetEventSlim _clientConnected = new();

    public void Dispose()
    {
        _serverStream?.Close();
        _serverClient?.Close();
        _testServer?.Stop();
        _clientConnected.Dispose();
    }

    /// <summary>
    /// Sets up a simple test server that sends queries and receives responses
    /// </summary>
    private async Task StartTestServerAsync(int port)
    {
        _testServer = new TcpListener(IPAddress.Loopback, port);
        _testServer.Start();

        _ = Task.Run(async () =>
        {
            _serverClient = await _testServer.AcceptTcpClientAsync();
            _serverStream = _serverClient.GetStream();
            _clientConnected.Set();
        });
    }

    /// <summary>
    /// Reads from the server's side of the socket until a whole control sequence has come in
    /// (ESC [, then anything, then a final byte from @ to ~), and returns the bytes from the ESC
    /// on. Empty when nothing came in ten seconds.
    /// </summary>
    /// <remarks>
    /// A blocking read with a deadline: the read itself is the signal that the reply is there.
    /// Until 30 November 2026 these tests slept 500 ms, then read only if DataAvailable was
    /// already true, which fails on a slow machine (CLAUDE.md, "Never wait on the clock and then
    /// assert").
    /// </remarks>
    private async Task<byte[]> ReadReplyAsync(NetworkStream stream)
    {
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        deadline.CancelAfter(TimeSpan.FromSeconds(10));
        var received = new List<byte>();
        var buffer = new byte[256];
        try
        {
            while (true)
            {
                int bytesRead = await stream.ReadAsync(buffer, deadline.Token);
                if (bytesRead == 0)
                {
                    break;
                }

                for (int i = 0; i < bytesRead; i++)
                {
                    received.Add(buffer[i]);
                }

                int start = received.IndexOf(0x1B);
                if (start >= 0 && received.Count > start + 2 && received[start + 1] == (byte)'[')
                {
                    byte last = received[received.Count - 1];
                    if (last >= 0x40 && last <= 0x7E)
                    {
                        return received.GetRange(start, received.Count - start).ToArray();
                    }
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Ten seconds and no whole reply: the caller's assert reports it.
        }

        return Array.Empty<byte>();
    }

    [Fact(Skip = "Requires manual TestServer - run manually when debugging")]
    public async Task TerminalSession_ShouldSendResponse_WhenConnectedToTestServer()
    {
        // This test requires TestServer to be running manually
        // Start TestServer: dotnet run --project tests/RetroTerm.TestServer

        // Arrange
        var emulator = new TDV2215Emulator(80, 24);
        var session = new TerminalSession(emulator, "Test");
        var connection = new TelnetConnection("localhost", 8080);

        // Monitor responses received by server (would need to be implemented in TestServer)
        // For now, we'll just verify connection works - no response counters yet.

        // Act
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        // Wait a bit for connection to stabilize
        await Task.Delay(500, TestContext.Current.CancellationToken);

        // Send a query manually through the connection to test response
        // In real scenario, TestServer sends the query
        var query = new byte[] { 0x1B, 0x5B, 0x63 }; // ESC [ c (Primary DA)
        await connection.SendAsync(query, TestContext.Current.CancellationToken);

        // Wait for response
        await Task.Delay(1000, TestContext.Current.CancellationToken);

        // Assert
        Assert.True(session.IsConnected);

        // Cleanup
        await session.DisconnectAsync();
    }

    [Fact]
    public async Task TerminalSession_ShouldReceiveQueryAndSendResponse_ThroughMockServer()
    {
        // Arrange - Create a simple mock server
        const int port = 9999;
        await StartTestServerAsync(port);

        var emulator = new TDV2215Emulator(80, 24);
        var session = new TerminalSession(emulator, "Test");
        var connection = new TelnetConnection("localhost", port);

        // Wire TDV query/response handling
        session.WireTDVQueryResponse();

        var responseReceived = false;
        var responseBytes = Array.Empty<byte>();

        // No wait for the server: Start() has the socket listening before StartTestServerAsync
        // returns.
        // Connect client
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        // Wait for connection to be established
        _clientConnected.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Act - Server sends Primary DA query: ESC [ c
        if (_serverStream != null)
        {
            var query = new byte[] { 0x1B, 0x5B, 0x63 }; // ESC [ c
            await _serverStream.WriteAsync(query, TestContext.Current.CancellationToken);
            await _serverStream.FlushAsync(TestContext.Current.CancellationToken);

            // Read response
            responseBytes = await ReadReplyAsync(_serverStream);
            responseReceived = responseBytes.Length > 0;
        }

        // Assert
        Assert.True(session.IsConnected);
        Assert.True(responseReceived, "Response should have been received by server");
        Assert.NotEmpty(responseBytes);

        var responseString = Encoding.UTF8.GetString(responseBytes);
        Assert.StartsWith("\x1b[", responseString);

        // Cleanup
        await session.DisconnectAsync();
    }

    [Fact]
    public async Task TerminalSession_ShouldSendSecondaryDAResponse_WhenQueryReceived()
    {
        // Arrange
        const int port = 9998;
        await StartTestServerAsync(port);

        var emulator = new TDV2215Emulator(80, 24);
        var session = new TerminalSession(emulator, "Test");
        var connection = new TelnetConnection("localhost", port);

        // Wire TDV query/response handling
        session.WireTDVQueryResponse();

        var responseReceived = false;
        var responseBytes = Array.Empty<byte>();

        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        _clientConnected.Wait(TimeSpan.FromSeconds(5), TestContext.Current.CancellationToken);

        // Act - Server sends Secondary DA query: ESC [ > c
        if (_serverStream != null)
        {
            var query = new byte[] { 0x1B, 0x5B, 0x3E, 0x63 }; // ESC [ > c
            await _serverStream.WriteAsync(query, TestContext.Current.CancellationToken);
            await _serverStream.FlushAsync(TestContext.Current.CancellationToken);

            responseBytes = await ReadReplyAsync(_serverStream);
            responseReceived = responseBytes.Length > 0;
        }

        // Assert
        Assert.True(responseReceived);
        var responseString = Encoding.UTF8.GetString(responseBytes);
        Assert.StartsWith("\x1b[>", responseString);
        Assert.Contains("115", responseString); // TDV 2215 firmware id

        await session.DisconnectAsync();
    }
}

