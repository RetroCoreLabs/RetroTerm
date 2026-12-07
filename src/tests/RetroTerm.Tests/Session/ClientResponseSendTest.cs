//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Protocols.Net;
using RetroTerm.Core.Protocols.TelnetServer.Utilities;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.Session;

// These tests check that a TDV emulator's replies reach the host. They used a TDV 2200 until
// 7 December 2026, when the TDV 2200 stopped answering CSI c, ESC Z and CSI 5 n because its
// firmware does not (shared TDV 2200 spec; Ronny's decision). The TDV 2215 still answers
// through the same TDV reply path, so it stands in as the terminal under test here.
/// <summary>
/// Test to verify that client actually sends responses over TCP
/// This simulates the exact Desktop app scenario
/// </summary>
public class ClientResponseSendTest : IDisposable
{
    private TcpListener? _server;
    private TcpClient? _serverClient;
    private TerminalSession? _session;
    private IConnection? _connection;
    private TDV2215Emulator? _emulator;
    private NetworkStream? _serverStream;
    private int _serverPort = 0;
    private byte[]? _receivedResponse;

    public void Dispose()
    {
        _session?.DisconnectAsync().GetAwaiter().GetResult();
        _session?.Dispose();
        _connection?.DisconnectAsync().GetAwaiter().GetResult();
        _connection?.Dispose();
        _serverStream?.Close();
        _serverClient?.Close();
        _server?.Stop();
    }

    private async Task SetupAsync()
    {
        // Start TCP server
        _server = new TcpListener(IPAddress.Loopback, 0);
        _server.Start();
        _serverPort = ((IPEndPoint)_server.LocalEndpoint).Port;

        // Create emulator and session EXACTLY like Desktop app
        _emulator = new TDV2215Emulator(80, 24);
        _session = new TerminalSession(_emulator, "RetroTerm");

        // Create connection EXACTLY like Desktop app
        var parameters = new ConnectionFactory.ConnectionParameters
        {
            Protocol = ConnectionFactory.ProtocolType.Telnet,
            Host = "127.0.0.1",
            Port = _serverPort,
            EmulatorType = "TDV2215"
        };

        _connection = ConnectionFactory.CreateConnection(parameters);

        // Connect EXACTLY like Desktop app
        await _session.ConnectAsync(_connection);

        // Accept server connection
        _serverClient = await _server.AcceptTcpClientAsync();
        _serverStream = _serverClient.GetStream();

        // Send Telnet negotiation. No wait after it: the client reads the stream in order, so
        // the negotiation is handled before the query that follows it, and the reply is read
        // below until it is complete rather than after a fixed sleep.
        var negotiator = new RetroTerm.Core.Protocols.TelnetServer.Telnet.TelnetNegotiator(_serverStream);
        await negotiator.SendInitialAsync();
    }

    [Fact]
    public async Task Client_ShouldSendPrimaryDAResponse_WhenQueryReceived()
    {
        // Arrange
        await SetupAsync();
        var query = TDVSequenceBuilder.BuildDAQuery();

        // Act - Send query from server
        await _serverStream!.WriteAsync(query, TestContext.Current.CancellationToken);
        await _serverStream.FlushAsync(TestContext.Current.CancellationToken);

        // Read until the whole reply is in: the terminal's own negotiation answers may come
        // first, so keep reading until the text with Telnet bytes stripped holds an ESC and the
        // DA reply's final 'c' after it. A deadline stops the read if no reply ever comes.
        var buffer = new byte[256];
        var bytesRead = 0;
        var collected = new System.Collections.Generic.List<byte>();
        using (var deadline = System.Threading.CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken))
        {
            deadline.CancelAfter(5000);
            try
            {
                while (true)
                {
                    var n = await _serverStream.ReadAsync(buffer, deadline.Token);
                    if (n == 0)
                    {
                        break;
                    }

                    for (var i = 0; i < n; i++)
                    {
                        collected.Add(buffer[i]);
                    }

                    var soFar = RetroTerm.Core.Protocols.TelnetServer.Telnet.TelnetCodec.StripIac(collected.ToArray());
                    var esc = soFar.IndexOf('\x1B');
                    if (esc >= 0 && soFar.IndexOf('c', esc) > esc)
                    {
                        break;
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // No complete reply before the deadline; the asserts below say what did arrive.
            }
        }

        bytesRead = collected.Count;
        if (bytesRead > 0)
        {
            _receivedResponse = collected.ToArray();
        }

        // Assert
        System.Console.WriteLine($"[ClientResponseSendTest] Query sent: {BitConverter.ToString(query)}");
        System.Console.WriteLine($"[ClientResponseSendTest] Response received: {bytesRead} bytes");
        if (_receivedResponse != null)
        {
            System.Console.WriteLine($"[ClientResponseSendTest] Response bytes: {BitConverter.ToString(_receivedResponse)}");

            // Strip Telnet protocol bytes (like TestServer does)
            var stripped = RetroTerm.Core.Protocols.TelnetServer.Telnet.TelnetCodec.StripIac(_receivedResponse);
            System.Console.WriteLine($"[ClientResponseSendTest] After StripIac: {stripped.Length} chars");

            // Extract response (escape sequence) from mixed data
            var escIndex = stripped.IndexOf('\x1B');
            if (escIndex >= 0)
            {
                var extractedResponse = stripped.Substring(escIndex);
                System.Console.WriteLine($"[ClientResponseSendTest] Extracted response: {BitConverter.ToString(Encoding.UTF8.GetBytes(extractedResponse))}");

                // Validate it's a valid DA response
                var daResponse = RetroTerm.Core.Protocols.TelnetServer.Utilities.TDVResponseValidator.ParseDAResponse(extractedResponse);
                Assert.True(daResponse.IsValid, $"Response must be valid DA response. Got: {extractedResponse}");
                System.Console.WriteLine($"[ClientResponseSendTest] ✓ Valid DA response detected!");
            }
            else
            {
                Assert.Fail($"CRITICAL: No ESC found in stripped response! Stripped data: {BitConverter.ToString(Encoding.UTF8.GetBytes(stripped))}");
            }
        }
        else
        {
            Assert.Fail($"CRITICAL: No response received! Client must send response!");
        }
    }
}

