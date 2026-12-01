//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Globalization;

namespace RetroTerm.Core.Protocols.WebSocket.Gateway.Ethernet;

/// <summary>
/// Turns one line of text into an <see cref="IEthernetBackend"/>, so the whole mapping choice is
/// a single value in the settings file and a single field in the UI.
///
/// The grammar is deliberately the same as RetroCore's, so a spec that works in one product works
/// in the other and can be copied between them:
///
///     (empty) | none | null        discard everything
///     pcap:&lt;interface&gt;             a real host adapter, by index or name substring
///     tcp:&lt;host&gt;:&lt;port&gt;            join a segment by dialling out
///     &lt;host&gt;:&lt;port&gt;                same, shorthand
///     tcp-listen:&lt;port&gt;            BE the segment; peers dial in
///     listen:&lt;port&gt;                same, shorthand
///     hub | hub: | hub:&lt;port&gt;       same: BE the segment, any number of peers (RetroIO's
///                                  word for a many-member hub; 3094 when no port is given)
///     udp                          multicast segment on the defaults
///     udp:&lt;port&gt;                   multicast on the default group
///     udp:&lt;group&gt;:&lt;port&gt;           multicast, fully specified
///
/// Note on <c>listen:</c>: here it is a hub that takes any number of peers. In RetroIO
/// (<c>TcpEthernetBackend.FromSpec</c>) the same word waits for ONE peer, and RetroIO spells a
/// many-member hub <c>hub:&lt;port&gt;</c> (<c>TcpHubBackend.CreateFromSpec</c>). Both words are
/// read here, so a <c>hub:</c> spec copied from RetroIO or RetroCore means the same thing in
/// RetroTerm instead of being taken as a host called "hub".
/// </summary>
public static class EthernetBackendFactory
{
    /// <summary>
    /// Where RetroServer's COSMOS Ethernet hub listens when it runs on this PC: its default port
    /// 5010 on 127.0.0.1 (RetroIO <c>XmsgHubServerConfiguration</c>). The one place this value
    /// lives, because port 5010 is also gateway.js's default HDLC line 0 in nd100x and may change.
    /// </summary>
    public const string CosmosHubOnThisPc = "127.0.0.1:5010";

    /// <summary>Build the backend named by <paramref name="spec"/>. Never returns null and never
    /// throws on a malformed spec: an unparseable mapping becomes the null backend, because a
    /// typo in a settings file must not stop the gateway from serving terminals and disks.</summary>
    public static IEthernetBackend FromSpec(string? spec)
    {
        if (string.IsNullOrWhiteSpace(spec))
        {
            return new NullEthernetBackend();
        }

        string s = spec.Trim();

        if (s.Equals("none", StringComparison.OrdinalIgnoreCase) ||
            s.Equals("null", StringComparison.OrdinalIgnoreCase))
        {
            return new NullEthernetBackend();
        }

        if (s.StartsWith("pcap:", StringComparison.OrdinalIgnoreCase))
        {
            string iface = s.Substring("pcap:".Length).Trim();
            return iface.Length == 0 ? new NullEthernetBackend() : new PcapEthernetBackend(iface);
        }

        if (s.Equals("udp", StringComparison.OrdinalIgnoreCase))
        {
            return new UdpEthernetBackend(UdpEthernetBackend.DefaultGroup, RethProtocol.DefaultPort);
        }

        if (s.StartsWith("udp:", StringComparison.OrdinalIgnoreCase))
        {
            string rest = s.Substring("udp:".Length).Trim();
            int colon = rest.LastIndexOf(':');
            if (colon > 0)
            {
                return new UdpEthernetBackend(rest.Substring(0, colon), ParsePort(rest.Substring(colon + 1)));
            }

            // A bare number is a port on the default group; anything else is a group.
            return int.TryParse(rest, NumberStyles.Integer, CultureInfo.InvariantCulture, out int onlyPort)
                ? new UdpEthernetBackend(UdpEthernetBackend.DefaultGroup, onlyPort)
                : new UdpEthernetBackend(rest, RethProtocol.DefaultPort);
        }

        // RetroIO's hub word, read as RetroIO reads it (TcpHubBackend.CreateFromSpec): "hub" and
        // "hub:" on the default port, "hub:<port>" on that port. RetroIO throws on a bad port;
        // here a bad port falls back to the default, like every other word in this factory,
        // because a typo must not stop the gateway.
        if (s.Equals("hub", StringComparison.OrdinalIgnoreCase))
        {
            return new RethHubBackend(RethProtocol.DefaultPort);
        }

        if (s.StartsWith("hub:", StringComparison.OrdinalIgnoreCase))
        {
            return new RethHubBackend(ParsePort(s.Substring("hub:".Length)));
        }

        if (s.StartsWith("tcp-listen:", StringComparison.OrdinalIgnoreCase))
        {
            return new RethHubBackend(ParsePort(s.Substring("tcp-listen:".Length)));
        }

        if (s.StartsWith("listen:", StringComparison.OrdinalIgnoreCase))
        {
            return new RethHubBackend(ParsePort(s.Substring("listen:".Length)));
        }

        if (s.StartsWith("tcp:", StringComparison.OrdinalIgnoreCase))
        {
            s = s.Substring("tcp:".Length).Trim();
        }

        // What is left is host:port, or a bare host on the default port.
        int sep = s.LastIndexOf(':');
        if (sep > 0)
        {
            return new RethTcpBackend(s.Substring(0, sep), ParsePort(s.Substring(sep + 1)));
        }

        return s.Length == 0
            ? new NullEthernetBackend()
            : new RethTcpBackend(s, RethProtocol.DefaultPort);
    }

    private static int ParsePort(string text)
        => int.TryParse(text.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out int port) && port > 0
            ? port
            : RethProtocol.DefaultPort;
}
