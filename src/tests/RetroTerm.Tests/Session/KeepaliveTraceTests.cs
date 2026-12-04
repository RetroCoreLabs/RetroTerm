//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Protocols.Net;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using Xunit;

namespace RetroTerm.Tests.Session;

/// <summary>
/// Every keepalive NOP a session's connection sends is in the protocol trace, as one TX telnet
/// entry stamped with that session.
/// </summary>
/// <remarks>
/// Why, 4 December 2026: a RetroCore terminal port passed each NOP to SINTRAN as two typed
/// characters, and the trace showed SINTRAN's "??" arriving every 240 seconds with nothing sent
/// before it, because the NOP goes out through the connection's own write path, under the
/// session's tracing. The tick is called directly; no test waits for the timer.
/// </remarks>
[Collection("ProtocolTracer")]
public sealed class KeepaliveTraceTests : IDisposable
{
    public KeepaliveTraceTests()
    {
        ProtocolTracer.ResetForTesting();
    }

    public void Dispose()
    {
        ProtocolTracer.ResetForTesting();
    }

    [Fact]
    public async Task AKeepaliveNopIsTracedAsSentByItsSession()
    {
        var token = TestContext.Current.CancellationToken;
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var session = new TerminalSession(new VT100Emulator(80, 24), "KeepaliveTrace");
        var connection = new TelnetConnection("127.0.0.1", port, useTls: false, acceptInvalidCertificate: false, keepaliveSeconds: 240);
        Task<Socket> accept = listener.AcceptSocketAsync(token).AsTask();
        await session.ConnectAsync(connection, token);
        using Socket server = await accept.WaitAsync(TimeSpan.FromSeconds(10), token);

        ProtocolTracer.Enabled = true;
        await connection.Keepalive.TickAsync();

        ProtocolTraceEntry? nop = null;
        ProtocolTraceEntry[] entries = ProtocolTracer.GetEntries();
        for (int i = 0; i < entries.Length; i++)
        {
            if (entries[i].Kind == TraceKind.Telnet)
            {
                Assert.Null(nop);
                nop = entries[i];
            }
        }

        Assert.NotNull(nop);
        Assert.Equal(TraceDirection.Tx, nop.Direction);
        Assert.Equal(new byte[] { 0xFF, 0xF1 }, nop.Bytes);
        Assert.Equal("IAC NOP", nop.Mnemonic);
        Assert.Equal(session.ProtocolTrace.SessionId, nop.SessionId);
    }
}
