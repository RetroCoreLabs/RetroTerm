//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;

namespace RetroTerm.Core.Session;

/// <summary>
/// Headless <see cref="ITerminalSessionHost"/>: sessions live in this process with no
/// UI attached. Used by tests today and by a future console-hosted MCP server.
/// The desktop app has its own implementation that creates tabs instead.
///
/// Thread-safe: MCP calls arrive on arbitrary threads.
/// </summary>
public sealed class InProcessSessionHost : ITerminalSessionHost, IDisposable
{
    private readonly object _lock = new object();
    private readonly Dictionary<Guid, TerminalSession> _sessions = new Dictionary<Guid, TerminalSession>();

    // Connection creation is pluggable so tests can hand out InMemoryConnection.
    private readonly Func<ConnectionFactory.ConnectionParameters, IConnection> _connectionFactory;

    public InProcessSessionHost() : this(ConnectionFactory.CreateConnection)
    {
    }

    public InProcessSessionHost(Func<ConnectionFactory.ConnectionParameters, IConnection> connectionFactory)
    {
        _connectionFactory = connectionFactory ?? throw new ArgumentNullException(nameof(connectionFactory));
    }

    public async Task<Guid> OpenSessionAsync(ConnectionFactory.ConnectionParameters parameters, CancellationToken cancellationToken = default)
    {
        if (parameters == null) throw new ArgumentNullException(nameof(parameters));

        // The connection's terminal, with a 3278's larger screen when it has one, by the same
        // factory method the desktop tab uses.
        var emulator = EmulatorFactory.CreateForConnection(parameters);
        var session = new TerminalSession(emulator, parameters.DisplayName);
        // The card reader and the double click, by the rule the desktop tab and CONNECT use.
        Ibm3270ConnectionSettings.ApplyToSession(session, parameters);
        // Auto resize, kept on the session as CONNECT and the desktop tab keep it. There is no
        // window here, so nothing ever asks for a new size; it is carried so the session says
        // the same thing whichever host opened it.
        session.AutoResize = parameters.FollowWindowSize;
        var connection = _connectionFactory(parameters);

        try
        {
            // The connection's 3270 code page, by the same helper the desktop tab uses, before
            // the first byte arrives. A page the terminal refuses fails the open by name.
            var codePageProblem = await Ibm3270ConnectionSettings.ApplyCodePageAsync(session, parameters.CodePage).ConfigureAwait(false);
            if (codePageProblem != null)
            {
                throw new InvalidOperationException(codePageProblem);
            }


            await session.ConnectAsync(connection, cancellationToken).ConfigureAwait(false);
        }
        catch
        {
            session.Dispose();
            throw;
        }

        var id = Guid.NewGuid();
        lock (_lock)
        {
            _sessions.Add(id, session);
        }
        return id;
    }

    public TerminalSession? GetSession(Guid id)
    {
        lock (_lock)
        {
            return _sessions.TryGetValue(id, out var session) ? session : null;
        }
    }

    public IReadOnlyList<SessionInfo> ListSessions()
    {
        var result = new List<SessionInfo>();
        lock (_lock)
        {
            // Dictionary enumeration under the lock; session list is tiny.
            var e = _sessions.GetEnumerator();
            while (e.MoveNext())
            {
                var session = e.Current.Value;
                result.Add(new SessionInfo(e.Current.Key, session.Title, session.IsConnected,
                    session.Emulator.GetType().Name));
            }
        }
        return result;
    }

    public async Task CloseSessionAsync(Guid id)
    {
        TerminalSession? session;
        lock (_lock)
        {
            if (!_sessions.TryGetValue(id, out session))
            {
                return;
            }
            _sessions.Remove(id);
        }

        try
        {
            await session!.DisconnectAsync().ConfigureAwait(false);
        }
        finally
        {
            session!.Dispose();
        }
    }

    public void Dispose()
    {
        List<TerminalSession> toDispose;
        lock (_lock)
        {
            toDispose = new List<TerminalSession>(_sessions.Count);
            var e = _sessions.GetEnumerator();
            while (e.MoveNext())
            {
                toDispose.Add(e.Current.Value);
            }
            _sessions.Clear();
        }
        for (int i = 0; i < toDispose.Count; i++)
        {
            try { toDispose[i].Dispose(); } catch { /* best effort on shutdown */ }
        }
    }
}
