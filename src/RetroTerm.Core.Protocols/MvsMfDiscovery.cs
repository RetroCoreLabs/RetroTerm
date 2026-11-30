//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Threading;
using System.Threading.Tasks;

namespace RetroTerm.Core.Protocols;

/// <summary>
/// Finds mvsMF (the z/OSMF-style REST service for MVS 3.8J) on a host, by asking for
/// <c>/zosmf/info</c> on a short fixed list of ports. Never a port scan: only the ports in the list
/// are tried, one after the other, each with its own time limit, and the first that answers like
/// mvsMF wins.
/// </summary>
/// <remarks>
/// <para>
/// What counts as "mvsMF is here" comes from what was measured on 28 November 2026
/// (docs\spec\IBM3270\MVSMF.md, "Measured: login" and "What RetroTerm's client must do"): mvsMF
/// answers <c>/zosmf/info</c> with no login as 401 with <c>WWW-Authenticate: Basic</c>, so that is
/// accepted as found. A 200 whose body names <c>zosmf_version</c> (what real z/OSMF and mvsMF with
/// a login answer) is accepted too. Anything else on a port (no answer, refused, another status, a
/// 200 page that is not the z/OSMF info) is not found.
/// </para>
/// <para>
/// The ports tried by default are <see cref="DefaultPorts"/>: 8080 is where TK5's HTTPD and mvsMF
/// listen (measured on the container); 80 is the plain HTTP port. Only plain HTTP is tried: TK5's
/// HTTPD has no TLS, and a z/OSMF on HTTPS is not handled here (not measured).
/// </para>
/// </remarks>
public static class MvsMfDiscovery
{
    /// <summary>
    /// The ports tried when none are given, in order: 8080 (TK5 HTTPD with mvsMF) and 80.
    /// </summary>
    public static readonly int[] DefaultPorts = { 8080, 80 };

    /// <summary>
    /// The time each port is given to answer, in milliseconds.
    /// </summary>
    public const int DefaultTimeoutPerPortMs = 2000;

    /// <summary>
    /// Asks each port in <paramref name="ports"/> for /zosmf/info on <paramref name="host"/> and
    /// returns the address of the first that answers like mvsMF.
    /// </summary>
    /// <param name="host">
    /// The host name or IP address, as the terminal connection has it.
    /// </param>
    /// <param name="ports">
    /// The ports to try, in order. Only these are tried.
    /// </param>
    /// <param name="timeoutPerPortMs">
    /// How long each port is given, in milliseconds.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops the search; the call then throws OperationCanceledException.
    /// </param>
    /// <returns>
    /// What was found, and for each port tried what it answered.
    /// </returns>
    public static async Task<MvsMfDiscoveryResult> DiscoverAsync(string host, IReadOnlyList<int> ports, int timeoutPerPortMs, CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(host))
            throw new ArgumentException("A host is needed", nameof(host));
        if (ports == null)
            throw new ArgumentNullException(nameof(ports));

        var tried = new List<string>(ports.Count);
        using var handler = new HttpClientHandler { UseCookies = false, AllowAutoRedirect = false, UseProxy = false };
        using var client = new HttpClient(handler) { Timeout = System.Threading.Timeout.InfiniteTimeSpan };

        for (int i = 0; i < ports.Count; i++)
        {
            int port = ports[i];
            string baseUrl = BaseUrl(host.Trim(), port);
            using var perPort = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            perPort.CancelAfter(timeoutPerPortMs);
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, baseUrl + "/zosmf/info");
                using HttpResponseMessage response = await client.SendAsync(request, perPort.Token).ConfigureAwait(false);
                int status = (int)response.StatusCode;
                if (response.StatusCode == HttpStatusCode.Unauthorized && SaysBasic(response))
                {
                    tried.Add(port.ToString(CultureInfo.InvariantCulture) + ": 401 asking for a Basic login (mvsMF)");
                    return new MvsMfDiscoveryResult(baseUrl, tried);
                }

                if (response.StatusCode == HttpStatusCode.OK)
                {
                    string body = await response.Content.ReadAsStringAsync().ConfigureAwait(false);
                    if (body.IndexOf("\"zosmf_version\"", StringComparison.Ordinal) >= 0)
                    {
                        tried.Add(port.ToString(CultureInfo.InvariantCulture) + ": 200 with the z/OSMF info");
                        return new MvsMfDiscoveryResult(baseUrl, tried);
                    }
                }

                tried.Add(port.ToString(CultureInfo.InvariantCulture) + ": " + status.ToString(CultureInfo.InvariantCulture) + ", not mvsMF");
            }
            catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
            {
                tried.Add(port.ToString(CultureInfo.InvariantCulture) + ": no answer within " + timeoutPerPortMs.ToString(CultureInfo.InvariantCulture) + " ms");
            }
            catch (HttpRequestException ex)
            {
                tried.Add(port.ToString(CultureInfo.InvariantCulture) + ": " + ex.Message);
            }
        }

        return new MvsMfDiscoveryResult(null, tried);
    }

    /// <summary>
    /// The address mvsMF is reached at for a host and port: http, the host (an IPv6 literal in
    /// brackets) and the port, with no path.
    /// </summary>
    /// <param name="host">
    /// The host name or IP address.
    /// </param>
    /// <param name="port">
    /// The port.
    /// </param>
    /// <returns>
    /// For example http://localhost:8080.
    /// </returns>
    public static string BaseUrl(string host, int port)
    {
        string h = host.IndexOf(':') >= 0 && !host.StartsWith("[", StringComparison.Ordinal) ? "[" + host + "]" : host;
        return "http://" + h + ":" + port.ToString(CultureInfo.InvariantCulture);
    }

    private static bool SaysBasic(HttpResponseMessage response)
    {
        // The collection has no indexer; its text is every challenge, comma separated, each
        // starting with its scheme ("Basic realm="TK5R"").
        string text = response.Headers.WwwAuthenticate.ToString();
        string[] parts = text.Split(',');
        for (int i = 0; i < parts.Length; i++)
        {
            if (parts[i].TrimStart().StartsWith("Basic", StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }
}

/// <summary>
/// The outcome of <see cref="MvsMfDiscovery.DiscoverAsync"/>.
/// </summary>
public sealed class MvsMfDiscoveryResult
{
    /// <summary>
    /// Creates a result.
    /// </summary>
    /// <param name="foundUrl">
    /// The address mvsMF answered at, or null when no port answered like mvsMF.
    /// </param>
    /// <param name="tried">
    /// One line per port tried, saying what it answered.
    /// </param>
    public MvsMfDiscoveryResult(string? foundUrl, IReadOnlyList<string> tried)
    {
        FoundUrl = foundUrl;
        Tried = tried;
    }

    /// <summary>
    /// The address mvsMF answered at (for example http://localhost:8080), or null.
    /// </summary>
    public string? FoundUrl { get; }

    /// <summary>
    /// One line per port tried, in order, saying what it answered.
    /// </summary>
    public IReadOnlyList<string> Tried { get; }
}
