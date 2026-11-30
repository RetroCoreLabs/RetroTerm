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
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Protocols;
using Xunit;

namespace RetroTerm.Tests.Protocols;

/// <summary>
/// MvsMfDiscovery: /zosmf/info asked on a short fixed list of ports. The answers the fake host
/// gives are the ones measured from the mvsMF container on 28 November 2026
/// (docs\spec\IBM3270\MVSMF.md, "Measured: login").
/// </summary>
public class MvsMfDiscoveryTests
{
    // The answer mvsMF 1.3.0 gives /zosmf/info without a login, as measured.
    internal const string MvsMfUnauthorized =
        "HTTP/1.1 401 Unauthorized\r\nServer: HTTPD Server\r\nX-Powered-By: MVSLOVERS\r\n"
        + "WWW-Authenticate: Basic realm=\"TK5R\"\r\nContent-Length: 0\r\nConnection: close\r\n\r\n";

    [Fact]
    public async Task A401AskingForABasicLoginIsMvsMf()
    {
        using var host = new FakeHttpHost(MvsMfUnauthorized);

        MvsMfDiscoveryResult result = await MvsMfDiscovery.DiscoverAsync("127.0.0.1", new[] { host.Port }, 2000, TestContext.Current.CancellationToken);

        Assert.Equal("http://127.0.0.1:" + host.Port, result.FoundUrl);
        Assert.Equal("GET /zosmf/info HTTP/1.1", host.FirstRequestLine);
    }

    [Fact]
    public async Task A200WithTheZosmfInfoIsMvsMf()
    {
        const string body = "{\"zosmf_hostname\":\"127.0.0.1\",\"zosmf_port\":\"18080\",\"zosmf_version\":\"1\",\"zosmf_full_version\":\"1.3.0\"}";
        using var host = new FakeHttpHost("HTTP/1.1 200 OK\r\nContent-Type: application/json\r\nContent-Length: "
            + body.Length + "\r\nConnection: close\r\n\r\n" + body);

        MvsMfDiscoveryResult result = await MvsMfDiscovery.DiscoverAsync("127.0.0.1", new[] { host.Port }, 2000, TestContext.Current.CancellationToken);

        Assert.Equal("http://127.0.0.1:" + host.Port, result.FoundUrl);
    }

    [Fact]
    public async Task AnOrdinaryWebPageIsNotMvsMf()
    {
        const string body = "<html>hello</html>";
        using var host = new FakeHttpHost("HTTP/1.1 200 OK\r\nContent-Type: text/html\r\nContent-Length: "
            + body.Length + "\r\nConnection: close\r\n\r\n" + body);

        MvsMfDiscoveryResult result = await MvsMfDiscovery.DiscoverAsync("127.0.0.1", new[] { host.Port }, 2000, TestContext.Current.CancellationToken);

        Assert.Null(result.FoundUrl);
        Assert.Single(result.Tried);
    }

    [Fact]
    public async Task A401WithNoBasicLoginIsNotMvsMf()
    {
        using var host = new FakeHttpHost("HTTP/1.1 401 Unauthorized\r\nWWW-Authenticate: Bearer\r\nContent-Length: 0\r\nConnection: close\r\n\r\n");

        MvsMfDiscoveryResult result = await MvsMfDiscovery.DiscoverAsync("127.0.0.1", new[] { host.Port }, 2000, TestContext.Current.CancellationToken);

        Assert.Null(result.FoundUrl);
    }

    [Fact]
    public async Task OnlyTheListedPortsAreTriedInOrderAndTheSearchStopsAtTheFirstFound()
    {
        int closedPort = FreePort();
        using var first = new FakeHttpHost(MvsMfUnauthorized);
        using var second = new FakeHttpHost(MvsMfUnauthorized);

        MvsMfDiscoveryResult result = await MvsMfDiscovery.DiscoverAsync("127.0.0.1", new[] { closedPort, first.Port, second.Port }, 2000, TestContext.Current.CancellationToken);

        Assert.Equal("http://127.0.0.1:" + first.Port, result.FoundUrl);
        Assert.Equal(2, result.Tried.Count);
        Assert.StartsWith(closedPort + ": ", result.Tried[0], StringComparison.Ordinal);
        Assert.Equal(1, first.Requests);
        Assert.Equal(0, second.Requests);
    }

    [Fact]
    public async Task APortThatNeverAnswersIsGivenUpAfterItsTimeLimit()
    {
        using var silent = new FakeHttpHost(null);

        MvsMfDiscoveryResult result = await MvsMfDiscovery.DiscoverAsync("127.0.0.1", new[] { silent.Port }, 200, TestContext.Current.CancellationToken);

        Assert.Null(result.FoundUrl);
        Assert.Contains("no answer within 200 ms", result.Tried[0], StringComparison.Ordinal);
    }

    [Fact]
    public void AnIPv6HostIsPutInBrackets()
    {
        Assert.Equal("http://[::1]:8080", MvsMfDiscovery.BaseUrl("::1", 8080));
        Assert.Equal("http://localhost:8080", MvsMfDiscovery.BaseUrl("localhost", 8080));
    }

    private static int FreePort()
    {
        var l = new TcpListener(IPAddress.Loopback, 0);
        l.Start();
        int port = ((IPEndPoint)l.LocalEndpoint).Port;
        l.Stop();
        return port;
    }
}

/// <summary>
/// A one-answer HTTP host on 127.0.0.1 for the tests: every connection gets the same raw answer
/// after its request head has arrived, or no answer at all when the answer is null.
/// </summary>
internal sealed class FakeHttpHost : IDisposable
{
    private readonly TcpListener _listener;
    private readonly string? _answer;
    private readonly CancellationTokenSource _stop = new();
    private int _requests;

    public FakeHttpHost(string? answer)
    {
        _answer = answer;
        _listener = new TcpListener(IPAddress.Loopback, 0);
        _listener.Start();
        Port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        _ = AcceptLoopAsync();
    }

    public int Port { get; }

    public int Requests => Volatile.Read(ref _requests);

    public string? FirstRequestLine { get; private set; }

    private async Task AcceptLoopAsync()
    {
        try
        {
            while (!_stop.IsCancellationRequested)
            {
                Socket socket = await _listener.AcceptSocketAsync(_stop.Token);
                _ = AnswerAsync(socket);
            }
        }
        catch (OperationCanceledException)
        {
            // Stopped by Dispose.
        }
        catch (SocketException)
        {
            // Stopped by Dispose.
        }
        catch (ObjectDisposedException)
        {
            // Stopped by Dispose.
        }
    }

    private async Task AnswerAsync(Socket socket)
    {
        using (socket)
        {
            var head = new StringBuilder();
            var buffer = new byte[4096];
            try
            {
                while (head.ToString().IndexOf("\r\n\r\n", StringComparison.Ordinal) < 0)
                {
                    int n = await socket.ReceiveAsync(buffer, SocketFlags.None, _stop.Token);
                    if (n == 0) return;
                    head.Append(Encoding.ASCII.GetString(buffer, 0, n));
                }

                string text = head.ToString();
                if (FirstRequestLine == null)
                    FirstRequestLine = text.Substring(0, text.IndexOf("\r\n", StringComparison.Ordinal));
                Interlocked.Increment(ref _requests);
                if (_answer == null)
                {
                    // Never answers: hold the connection until the test ends.
                    await Task.Delay(Timeout.Infinite, _stop.Token);
                    return;
                }

                await socket.SendAsync(Encoding.ASCII.GetBytes(_answer), SocketFlags.None, _stop.Token);
                socket.Shutdown(SocketShutdown.Both);
            }
            catch (OperationCanceledException)
            {
                // Stopped by Dispose.
            }
            catch (SocketException)
            {
                // The client went away.
            }
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
    }
}
