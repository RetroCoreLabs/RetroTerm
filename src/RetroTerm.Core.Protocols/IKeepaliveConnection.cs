//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Protocols;

/// <summary>
/// A connection that sends telnet keepalive NOPs (TelnetConnection and Tn3270Connection).
/// </summary>
/// <remarks>
/// Lets the session reach the keepalive without knowing the connection's type, so it can put
/// every NOP in the protocol trace.
/// </remarks>
public interface IKeepaliveConnection
{
    /// <summary>
    /// Gets the connection's keepalive.
    /// </summary>
    TelnetKeepalive Keepalive { get; }
}
