//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;

namespace RetroTerm.Desktop.Helpers;

/// <summary>
/// Static helpers for connection display formatting.
/// </summary>
public static class ConnectionDisplayHelper
{
    /// <summary>
    /// Returns a short protocol badge label (TEL, SSH, SER, GW, SIM, 3270, LPR).
    /// </summary>
    public static string GetProtocolBadge(string protocol)
    {
        return ConnectionFactory.ParseProtocolType(protocol) switch
        {
            ConnectionFactory.ProtocolType.SSH => "SSH",
            ConnectionFactory.ProtocolType.Serial => "SER",
            ConnectionFactory.ProtocolType.Gateway => "GW",
            ConnectionFactory.ProtocolType.OpcomSimulator => "SIM",
            ConnectionFactory.ProtocolType.TN3270 => "3270",
            ConnectionFactory.ProtocolType.LinePrinter => "LPR",
            _ => "TEL"
        };
    }

    /// <summary>
    /// Returns RetroFrame's item kind for a protocol: the kind whose colour its badge and its
    /// tile use (UI style guide, item colours).
    /// </summary>
    /// <remarks>
    /// Ronny, 2 December 2026: the protocol badges take the same kind colour as the side panel's
    /// tiles, one colour per connection type everywhere, so Serial is no longer orange. Until then
    /// the badges had fixed colours of their own (teal, blue, orange, violet, pale green). The
    /// OPCOM simulator and the line printer have no kind in RetroFrame and are drawn in the text
    /// colour.
    /// </remarks>
    /// <param name="protocol">
    /// The protocol name as saved in a connection.
    /// </param>
    /// <returns>
    /// The kind, or ItemKind.None for a protocol with no kind.
    /// </returns>
    public static RetroFrame.Avalonia.Themes.ItemKind GetProtocolKind(string protocol)
        => KindOf(ConnectionFactory.ParseProtocolType(protocol));

    /// <summary>
    /// Returns RetroFrame's item kind for a protocol type, as <see cref="GetProtocolKind"/>.
    /// </summary>
    /// <param name="protocol">
    /// The protocol type.
    /// </param>
    /// <returns>
    /// The kind, or ItemKind.None for a protocol with no kind.
    /// </returns>
    public static RetroFrame.Avalonia.Themes.ItemKind KindOf(ConnectionFactory.ProtocolType protocol)
    {
        return protocol switch
        {
            ConnectionFactory.ProtocolType.Telnet => RetroFrame.Avalonia.Themes.ItemKind.Telnet,
            ConnectionFactory.ProtocolType.SSH => RetroFrame.Avalonia.Themes.ItemKind.Ssh,
            ConnectionFactory.ProtocolType.TN3270 => RetroFrame.Avalonia.Themes.ItemKind.Ibm3270,
            ConnectionFactory.ProtocolType.Serial => RetroFrame.Avalonia.Themes.ItemKind.Serial,
            ConnectionFactory.ProtocolType.Gateway => RetroFrame.Avalonia.Themes.ItemKind.Gateway,
            _ => RetroFrame.Avalonia.Themes.ItemKind.None,
        };
    }

    /// <summary>
    /// Returns a detail string like "myhost:23 · 5m ago" for a connection.
    /// </summary>
    public static string GetConnectionDetail(HostConfiguration config)
    {
        string address = config.ToConnectionParameters().DisplayName;
        var lastUsed = GetRelativeTime(config.LastUsedAt);
        return $"{address} \u00b7 {lastUsed}";
    }

    /// <summary>
    /// Returns a human-readable relative time string (e.g., "5m ago", "3h ago").
    /// </summary>
    public static string GetRelativeTime(DateTime dateTime)
    {
        var utcNow = DateTime.UtcNow;
        var utcDate = dateTime.Kind == DateTimeKind.Utc ? dateTime : dateTime.ToUniversalTime();
        var diff = utcNow - utcDate;

        if (diff.TotalMinutes < 1) return "Just now";
        if (diff.TotalMinutes < 60) return $"{(int)diff.TotalMinutes}m ago";
        if (diff.TotalHours < 24) return $"{(int)diff.TotalHours}h ago";
        if (diff.TotalDays < 30) return $"{(int)diff.TotalDays}d ago";
        if (diff.TotalDays < 365) return $"{(int)(diff.TotalDays / 30)}mo ago";
        return "Never";
    }
}
