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
using RetroTerm.Core.Protocols.Net;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Session;

/// <summary>
/// The Break key on the VT special-keys bar (Ronny, 30 November 2026): SENDKEY VT.BREAK sends the
/// telnet BREAK command, IAC BRK (RFC 854: IAC is 255, BRK is 243), and is refused on a
/// connection that cannot carry a break.
/// </summary>
public class TelnetBreakKeyTests
{
    [Fact]
    public async Task VtBreakOnATelnetConnectionSendsIacBrkOnTheWire()
    {
        // A loopback server of the test's own, on a port the system picks.
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var session = new TerminalSession(new VT100Emulator(80, 24), "Break");
        var connection = new TelnetConnection("127.0.0.1", port);
        Task<TcpClient> accepting = listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken).AsTask();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        using TcpClient server = await accepting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        NetworkStream wire = server.GetStream();

        Assert.True(session.CanSendBreak);
        var registry = new CommandRegistry();
        registry.Register(new SendKeyCommand());
        var result = await registry.ExecuteAsync("SENDKEY", session,
            new CommandArgs().Set("key", "VT.BREAK"), TestContext.Current.CancellationToken);
        Assert.True(result.Success, result.Error);

        // The bytes cross a real socket, so the read itself is the signal waited on.
        var received = new List<byte>();
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var buffer = new byte[16];
        while (received.Count < 2)
        {
            int n = await wire.ReadAsync(buffer, timeout.Token);
            Assert.True(n > 0, "the client closed the connection");
            for (int i = 0; i < n; i++)
            {
                received.Add(buffer[i]);
            }
        }

        Assert.Equal(2, received.Count);
        Assert.Equal(0xFF, received[0]);
        Assert.Equal(0xF3, received[1]);

        await session.DisconnectAsync();
    }

    [Fact]
    public async Task VtBreakIsRefusedOnAConnectionThatCannotCarryABreak()
    {
        using var session = new TerminalSession(new VT100Emulator(80, 24), "NoBreak");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        connection.ClearSentData();

        Assert.False(session.CanSendBreak);
        var registry = new CommandRegistry();
        registry.Register(new SendKeyCommand());
        var result = await registry.ExecuteAsync("SENDKEY", session,
            new CommandArgs().Set("key", "VT.BREAK"), TestContext.Current.CancellationToken);
        Assert.False(result.Success);
        Assert.Contains("cannot carry a break", result.Error, StringComparison.Ordinal);
        Assert.Empty(connection.GetSentData());
    }
}
