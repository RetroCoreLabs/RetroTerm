//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using RetroTerm.Core.Protocols.Net;
using Xunit;

namespace RetroTerm.Tests.Protocols;

/// <summary>
/// BUGS.md B12: the address SSHConnection hands to SSH.NET. SSH.NET opens its own socket and tries
/// the addresses of a name one after the other, so "localhost" against an IPv4-only listener used
/// to wait about 2 s on Windows for the refused ::1. SSHConnection now finds the address that
/// answers first (IPv6 and IPv4 together, through TcpConnector) and gives SSH.NET that IP.
/// </summary>
/// <remarks>
/// <para>
/// These tests assert on the address SSH.NET is given, not on time, so a slow machine cannot make
/// them pass or fail. When SSH.NET is given 127.0.0.1 it cannot try ::1 at all.
/// </para>
/// </remarks>
public class SshConnectAddressTests
{
    [Fact]
    public async Task LocalhostAgainstAnIPv4OnlyListenerGivesSshNetTheIPv4Address()
    {
        var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        try
        {
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;
            Task<Socket> accept = listener.AcceptSocketAsync(TestContext.Current.CancellationToken).AsTask();

            string address = await SSHConnection.ResolveAnsweringAddressAsync("localhost", port, TestContext.Current.CancellationToken);

            Assert.Equal("127.0.0.1", address);
            using Socket accepted = await accept;
        }
        finally
        {
            listener.Stop();
        }
    }

    [Fact]
    public async Task AnIPAddressLiteralIsPassedOnWithoutAProbe()
    {
        // Port 1 on a literal: if a probe were made it would be refused and throw.
        string address = await SSHConnection.ResolveAnsweringAddressAsync("127.0.0.1", 1, TestContext.Current.CancellationToken);

        Assert.Equal("127.0.0.1", address);
    }
}
