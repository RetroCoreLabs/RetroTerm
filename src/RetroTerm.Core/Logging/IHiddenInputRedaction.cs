//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Logging;

/// <summary>
/// A terminal whose outbound data can carry what the operator typed into a field the screen
/// does not show (the IBM 3270's non-display field, where TSO asks for the password), and
/// which can give a copy of that data with the hidden characters replaced, for logs and traces.
/// </summary>
/// <remarks>
/// TerminalSession hands every logger the copy and only the connection the real bytes: the
/// session data log (LOGSTART), the protocol trace (Protocol Monitor, TRACEREAD,
/// terminal_traceread) and the application log's byte dump. Added 28 November 2026, when it
/// was found that a password typed at the TSO logon screen went into all three as it was sent.
/// </remarks>
public interface IHiddenInputRedaction
{
    /// <summary>
    /// Gives the bytes to log for one outbound record.
    /// </summary>
    /// <remarks>
    /// Called on the session thread, straight after the terminal raised the record, so the
    /// terminal's screen is still the one the record was read from.
    /// </remarks>
    /// <param name="outbound">
    /// The record as it goes to the connection. Not changed.
    /// </param>
    /// <returns>
    /// The same array when nothing in it is hidden, otherwise a copy with every hidden character
    /// replaced.
    /// </returns>
    byte[] RedactHiddenInput(byte[] outbound);
}
