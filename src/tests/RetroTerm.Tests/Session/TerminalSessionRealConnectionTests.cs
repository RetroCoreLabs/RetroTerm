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
/// REAL integration tests that test the ACTUAL flow:
/// 1. Start a TCP server (like TestServer)
/// 2. Connect TerminalSession with TelnetConnection
/// 3. Send queries from server
/// 4. Verify responses are received by server
/// 
/// These tests catch the EXACT issue happening in manual testing
/// </summary>
public class TerminalSessionRealConnectionTests : IDisposable
{
    private TcpListener? _server;
    private TcpClient? _client;
    private NetworkStream? _serverStream;
    private readonly List<byte[]> _receivedResponses = new();
    private Task? _serverTask;
    private readonly CancellationTokenSource _cts = new();

    public void Dispose()
    {
        _cts.Cancel();
        WaitForServerToStop();
        _serverStream?.Close();
        _client?.Close();
        _server?.Stop();
        _cts.Dispose();
    }

    /// <summary>
    /// Waits for the server task to finish after its token was cancelled, and fails if it does not.
    /// </summary>
    /// <remarks>
    /// The server task ends in one of two ways once the token is cancelled, and both are normal:
    /// <para>
    /// Ran to completion: the delegate was running. The accept and the read both take the token,
    /// so cancelling ends whichever one is waiting, and the delegate's own catch ends it quietly.
    /// </para>
    /// <para>
    /// Cancelled: the token was cancelled before the thread pool started the delegate, so Task.Run
    /// never ran it. Task.Wait throws an AggregateException holding a TaskCanceledException for
    /// that, which is accepted here and nothing else is. Any other exception, or a server that has
    /// not stopped within the second, fails the test.
    /// </para>
    /// Until 30 November 2026 the accept did not take the token, so a server nobody connected to
    /// sat in it until the one-second wait ran out, and the cancelled case threw out of Dispose.
    /// </remarks>
    private void WaitForServerToStop()
    {
        if (_serverTask == null)
        {
            return;
        }

        try
        {
            if (!_serverTask.Wait(TimeSpan.FromSeconds(1)))
            {
                throw new TimeoutException("the test server did not stop within one second of being cancelled");
            }
        }
        catch (AggregateException ex) when (_serverTask.IsCanceled && ex.InnerExceptions.Count == 1 && ex.InnerExceptions[0] is TaskCanceledException)
        {
            // Cancelled before it started: the expected end, see the remarks.
        }
    }

    /// <summary>
    /// Starts a TCP server that receives responses from client
    /// </summary>
    private async Task StartResponseReceiverServerAsync(int port)
    {
        _server = new TcpListener(IPAddress.Loopback, port);
        _server.Start();

        _serverTask = Task.Run(async () =>
        {
            try
            {
                _client = await _server.AcceptTcpClientAsync(_cts.Token);
                _serverStream = _client.GetStream();

                // Continuously read responses
                var buffer = new byte[4096];
                while (!_cts.Token.IsCancellationRequested)
                {
                    try
                    {
                        var bytesRead = await _serverStream.ReadAsync(buffer, _cts.Token);
                        if (bytesRead == 0) break;

                        var response = new byte[bytesRead];
                        Array.Copy(buffer, response, bytesRead);
                        lock (_receivedResponses)
                        {
                            _receivedResponses.Add(response);
                        }
                    }
                    catch (OperationCanceledException)
                    {
                        break;
                    }
                }
            }
            catch (Exception)
            {
                // Server stopped
            }
        }, _cts.Token);

        // No wait here: Start() above has the socket listening before it returns, so the
        // client's connect is queued even if AcceptTcpClientAsync has not been reached yet.
        await Task.CompletedTask;
    }

    /// <summary>
    /// Waits until the server has received at least <paramref name="minCount"/> replies that are
    /// control sequences (start with ESC [), and returns them in order.
    /// </summary>
    /// <remarks>
    /// The bytes cross a real socket, so TerminalSession.FlushAsync cannot see them; this polls
    /// what the server has read, with a deadline, the way
    /// TerminalSessionTestServerIntegrationTests.WaitForResponseAsync does. Anything else the
    /// client sends (a telnet negotiation) is left out, so it cannot be taken for the reply. Until
    /// 30 November 2026 these tests slept 500 ms and then looked, which fails on a slow machine
    /// (CLAUDE.md, "Never wait on the clock and then assert").
    /// </remarks>
    private async Task<List<string>> WaitForRepliesAsync(int minCount)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (true)
        {
            var replies = new List<string>();
            lock (_receivedResponses)
            {
                for (int i = 0; i < _receivedResponses.Count; i++)
                {
                    string text = Encoding.UTF8.GetString(_receivedResponses[i]);
                    if (text.StartsWith("\x1b[", StringComparison.Ordinal))
                    {
                        replies.Add(text);
                    }
                }
            }

            if (replies.Count >= minCount || DateTime.UtcNow > deadline)
            {
                return replies;
            }

            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    /// <summary>
    /// Sends a query from server to client
    /// </summary>
    private async Task SendQueryFromServerAsync(byte[] query)
    {
        if (_serverStream == null)
        {
            // Wait for connection
            var timeout = DateTime.Now.AddSeconds(5);
            while (_serverStream == null && DateTime.Now < timeout)
            {
                await Task.Delay(50);
            }
        }

        if (_serverStream != null)
        {
            await _serverStream.WriteAsync(query);
            await _serverStream.FlushAsync();
        }
    }

    [Fact]
    public async Task TerminalSession_ShouldSendPrimaryDAResponse_WhenQueryReceivedFromRealServer()
    {
        // Arrange - Start server on port 9997
        const int port = 9997;
        await StartResponseReceiverServerAsync(port);

        var emulator = new TDV2215Emulator(80, 24);
        var session = new TerminalSession(emulator, "Test");
        var connection = new TelnetConnection("localhost", port);

        // Act - Connect client
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        // No sleep for the connection: SendQueryFromServerAsync waits for the server to have
        // accepted it.

        // Send Primary DA query from server: ESC [ c
        var query = new byte[] { 0x1B, 0x5B, 0x63 };
        await SendQueryFromServerAsync(query);

        var replies = await WaitForRepliesAsync(1);

        // Assert
        Assert.True(session.IsConnected, "Session should be connected");
        Assert.NotEmpty(replies);

        var responseString = replies[replies.Count - 1];

        Assert.StartsWith("\x1b[", responseString);
        Assert.Contains("c", responseString);

        // Cleanup
        await session.DisconnectAsync();
    }

    [Fact]
    public async Task TerminalSession_ShouldSendSecondaryDAResponse_WhenQueryReceivedFromRealServer()
    {
        // Arrange
        const int port = 9996;
        await StartResponseReceiverServerAsync(port);

        var emulator = new TDV2215Emulator(80, 24);
        var session = new TerminalSession(emulator, "Test");
        var connection = new TelnetConnection("localhost", port);

        // Act
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        // Send Secondary DA query: ESC [ > c
        var query = new byte[] { 0x1B, 0x5B, 0x3E, 0x63 };
        await SendQueryFromServerAsync(query);

        var replies = await WaitForRepliesAsync(1);

        // Assert
        Assert.True(session.IsConnected);
        Assert.NotEmpty(replies);

        var responseString = replies[replies.Count - 1];

        Assert.StartsWith("\x1b[>", responseString);
        Assert.Contains("115", responseString); // TDV 2215 firmware id
        Assert.EndsWith("c", responseString);

        await session.DisconnectAsync();
    }

    [Fact]
    public async Task TerminalSession_ShouldSendCPRResponse_WhenQueryReceivedFromRealServer()
    {
        // Arrange
        const int port = 9995;
        await StartResponseReceiverServerAsync(port);

        var emulator = new TDV2215Emulator(80, 24);
        var session = new TerminalSession(emulator, "Test");
        var connection = new TelnetConnection("localhost", port);

        // Act
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        // Move cursor first
        var moveCursor = new byte[] { 0x1B, 0x5B, 0x35, 0x3B, 0x31, 0x30, 0x48 }; // ESC [ 5 ; 10 H
        await SendQueryFromServerAsync(moveCursor);

        // No sleep between the move and the query: they go down one socket in order, and the
        // move sends no reply, so the one reply waited for below is the CPR.

        // Send CPR query: ESC [ 6 n
        var query = new byte[] { 0x1B, 0x5B, 0x36, 0x6E };
        await SendQueryFromServerAsync(query);

        var replies = await WaitForRepliesAsync(1);

        // Assert
        Assert.True(session.IsConnected);
        Assert.NotEmpty(replies);

        var responseString = replies[replies.Count - 1];

        Assert.StartsWith("\x1b[", responseString);
        Assert.EndsWith("R", responseString);
        Assert.Contains("5", responseString);
        Assert.Contains("10", responseString);

        await session.DisconnectAsync();
    }

    [Fact]
    public async Task TerminalSession_ShouldSendDSRResponse_WhenQueryReceivedFromRealServer()
    {
        // Arrange
        const int port = 9994;
        await StartResponseReceiverServerAsync(port);

        var emulator = new TDV2215Emulator(80, 24);
        var session = new TerminalSession(emulator, "Test");
        var connection = new TelnetConnection("localhost", port);

        // Act
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        // Send DSR query: ESC [ 5 n
        var query = new byte[] { 0x1B, 0x5B, 0x35, 0x6E };
        await SendQueryFromServerAsync(query);

        var replies = await WaitForRepliesAsync(1);

        // Assert
        Assert.True(session.IsConnected);
        Assert.NotEmpty(replies);

        var responseString = replies[replies.Count - 1];

        Assert.StartsWith("\x1b[", responseString);
        Assert.EndsWith("n", responseString);

        await session.DisconnectAsync();
    }

    [Fact]
    public async Task TerminalSession_ShouldSendMultipleResponses_WhenMultipleQueriesReceived()
    {
        // Arrange
        const int port = 9993;
        await StartResponseReceiverServerAsync(port);

        var emulator = new TDV2215Emulator(80, 24);
        var session = new TerminalSession(emulator, "Test");
        var connection = new TelnetConnection("localhost", port);

        // Act
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        // Send multiple queries
        var daQuery = new byte[] { 0x1B, 0x5B, 0x63 };
        await SendQueryFromServerAsync(daQuery);

        // The DA reply is in before the CPR query goes, so the two replies arrive as two reads.
        Assert.NotEmpty(await WaitForRepliesAsync(1));

        var cprQuery = new byte[] { 0x1B, 0x5B, 0x36, 0x6E };
        await SendQueryFromServerAsync(cprQuery);
        var replies = await WaitForRepliesAsync(2);

        // Assert
        Assert.True(session.IsConnected);
        Assert.True(replies.Count >= 2, $"Expected at least 2 responses, got {replies.Count}");

        // First response should be DA
        var firstResponse = replies[replies.Count - 2];
        Assert.StartsWith("\x1b[", firstResponse);

        // Second response should be CPR
        var secondResponse = replies[replies.Count - 1];
        Assert.StartsWith("\x1b[", secondResponse);
        Assert.EndsWith("R", secondResponse);

        await session.DisconnectAsync();
    }

    [Fact]
    public async Task TerminalSession_ShouldSendTDV1200SecondaryDA_WithCorrectFirmwareID()
    {
        // Arrange
        const int port = 9992;
        await StartResponseReceiverServerAsync(port);

        var emulator = new TDV1200Emulator(80, 24);
        var session = new TerminalSession(emulator, "Test");
        var connection = new TelnetConnection("localhost", port);

        // Act
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        var query = new byte[] { 0x1B, 0x5B, 0x3E, 0x63 };
        await SendQueryFromServerAsync(query);
        var replies = await WaitForRepliesAsync(1);

        // Assert
        Assert.NotEmpty(replies);
        var response = replies[replies.Count - 1];
        Assert.Contains("120", response); // TDV1200 firmware ID

        await session.DisconnectAsync();
    }

    [Fact]
    public async Task TerminalSession_ShouldSendTDV2215SecondaryDA_WithCorrectFirmwareID()
    {
        // Arrange
        const int port = 9991;
        await StartResponseReceiverServerAsync(port);

        var emulator = new TDV2215Emulator(80, 24);
        var session = new TerminalSession(emulator, "Test");
        var connection = new TelnetConnection("localhost", port);

        // Act
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        var query = new byte[] { 0x1B, 0x5B, 0x3E, 0x63 };
        await SendQueryFromServerAsync(query);
        var replies = await WaitForRepliesAsync(1);

        // Assert
        Assert.NotEmpty(replies);
        var response = replies[replies.Count - 1];
        Assert.Contains("115", response); // TDV2215 firmware ID

        await session.DisconnectAsync();
    }

    [Fact]
    public async Task TerminalSession_ShouldHandleByteByByteQuery_AndStillRespond()
    {
        // Arrange
        const int port = 9990;
        await StartResponseReceiverServerAsync(port);

        var emulator = new TDV2215Emulator(80, 24);
        var session = new TerminalSession(emulator, "Test");
        var connection = new TelnetConnection("localhost", port);

        // Act
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);

        // Send query byte by byte
        var query = new byte[] { 0x1B, 0x5B, 0x63 };
        foreach (var b in query)
        {
            await SendQueryFromServerAsync(new[] { b });

            // Deliberate pacing, not a wait for a result: the gap is what makes each byte go out
            // in its own write, which is the case under test. Nothing is asserted after it.
            await Task.Delay(50, TestContext.Current.CancellationToken);
        }

        var replies = await WaitForRepliesAsync(1);

        // Assert
        Assert.NotEmpty(replies);
        var response = replies[replies.Count - 1];
        Assert.StartsWith("\x1b[", response);

        await session.DisconnectAsync();
    }

    [Fact]
    public async Task TerminalSession_ShouldNotSendResponse_WhenNotConnected()
    {
        // Arrange
        const int port = 9989;
        await StartResponseReceiverServerAsync(port);

        var emulator = new TDV2215Emulator(80, 24);
        var session = new TerminalSession(emulator, "Test");
        var connection = new TelnetConnection("localhost", port);

        // Don't connect - send query directly to emulator
        var query = new byte[] { 0x1B, 0x5B, 0x63 };
        emulator.ProcessData(query);

        // No sleep: ProcessData raises the reply on this thread before it returns, and with no
        // connection there is no socket for it to reach the server through.
        // Assert - No connection, so no responses should be sent
        Assert.False(session.IsConnected);
        lock (_receivedResponses)
        {
            Assert.Empty(_receivedResponses);
        }
    }

    /// <summary>
    /// The clean-up must accept a server that was cancelled before its task ever started.
    /// </summary>
    /// <remarks>
    /// Found on GitHub, 30 November 2026: TerminalSession_ShouldNotSendResponse_WhenNotConnected
    /// failed in Dispose with "A task was canceled". That test is over in microseconds, so Dispose
    /// could cancel the token before the thread pool had started the Task.Run delegate; Task.Run
    /// then ends the task as Canceled without running it, and Task.Wait throws for a cancelled
    /// task. Cancelling first makes that order certain here. Dispose (run by xUnit after this
    /// method) is what is being tested.
    /// </remarks>
    [Fact]
    public async Task DisposeAcceptsAServerCancelledBeforeItStarted()
    {
        _cts.Cancel();
        await StartResponseReceiverServerAsync(9988);

        Assert.True(_serverTask!.IsCanceled, "the server task must end cancelled without running");
    }
}

