//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Net.Sockets;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Protocols;

namespace RetroTerm.Core.Protocols.Net;

/// <summary>
/// A plain TCP connection that only receives: the client end of a Hercules line printer whose
/// output is a socket ("000E 1403 1403 sockdev"). Every byte read is handed on as it is; there is
/// no telnet, no negotiation and nothing sent.
/// </summary>
/// <remarks>
/// <para>
/// Hercules listens on the port and, once a client is connected, writes each printed line to it;
/// it reads and throws away anything the client sends (SDL Hyperion printer.c, spthread: "Read and
/// ignore any data they send us"). Only one client at a time: a second one is refused while the
/// first is connected (sockdev.c, "connection ... rejected: client ... still connected").
/// </para>
/// <para>
/// <b>Nothing is sent.</b> A line printer has no keyboard, so <see cref="SendAsync"/> puts nothing
/// on the wire. A key pressed in the tab is the only way bytes reach it; they are counted and the
/// first time is written to the log, so it is visible rather than silent.
/// </para>
/// <para>
/// When nobody is connected, the guest's next print command gets Intervention Required from
/// Hercules (printer.c, open_printer returns -1 for a socket with no client, and the CCW ends
/// with SENSE_IR): the job waits on MVS until a client connects. Connecting RetroTerm is what
/// makes the printer ready.
/// </para>
/// </remarks>
public sealed class LinePrinterConnection : IConnection
{
    // A plain socket: TcpConnector picks it from every address the host name resolves to
    // (BUGS.md B12).
    private Socket? _client;
    private NetworkStream? _stream;
    private CancellationTokenSource? _receiveCts;
    private Task? _receiveTask;
    private long _bytesNotSent;

    private readonly string _host;
    private readonly int _port;

    /// <summary>
    /// Creates the connection; nothing happens until <see cref="ConnectAsync"/>.
    /// </summary>
    /// <param name="host">
    /// The machine Hercules runs on.
    /// </param>
    /// <param name="port">
    /// The port in the printer's device statement.
    /// </param>
    public LinePrinterConnection(string host, int port)
    {
        if (string.IsNullOrWhiteSpace(host))
            throw new ArgumentException("Host cannot be empty", nameof(host));
        if (port <= 0 || port > 65535)
            throw new ArgumentException("Port must be between 1 and 65535", nameof(port));

        _host = host;
        _port = port;
        Description = $"{host}:{port} (line printer)";
        Status = ConnectionStatus.Disconnected;
    }

    /// <inheritdoc/>
    public ConnectionStatus Status { get; private set; }

    /// <inheritdoc/>
    public string ConnectionType => "LinePrinter";

    /// <inheritdoc/>
    public string Description { get; }

    /// <summary>
    /// Gets how many bytes the tab tried to send and were not sent (keys pressed in the tab).
    /// </summary>
    public long BytesNotSent => Interlocked.Read(ref _bytesNotSent);

    /// <inheritdoc/>
    public event Action<ConnectionStatus>? StatusChanged;

    /// <inheritdoc/>
    public event Action<ReadOnlyMemory<byte>>? DataReceived;

    /// <inheritdoc/>
    public event Action<Exception>? ErrorOccurred;

    /// <inheritdoc/>
    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (Status != ConnectionStatus.Disconnected)
            throw new InvalidOperationException($"Cannot connect when status is {Status}");

        try
        {
            SetStatus(ConnectionStatus.Connecting);
            _client = await TcpConnector.ConnectAsync(_host, _port, cancellationToken).ConfigureAwait(false);
            _stream = new NetworkStream(_client, ownsSocket: true);
            _receiveCts = new CancellationTokenSource();
            _receiveTask = ReceiveLoopAsync(_stream, _receiveCts.Token);
            SetStatus(ConnectionStatus.Connected);
        }
        catch (Exception ex)
        {
            SetStatus(ConnectionStatus.Error);
            ErrorOccurred?.Invoke(ex);
            throw;
        }
    }

    /// <summary>
    /// Sends nothing: a line printer receives only (see the class remarks). The bytes are counted
    /// in <see cref="BytesNotSent"/>, and the first time is logged.
    /// </summary>
    /// <param name="data">
    /// The bytes the tab wanted to send.
    /// </param>
    /// <param name="cancellationToken">
    /// Not used.
    /// </param>
    /// <returns>
    /// A finished task.
    /// </returns>
    public Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        if (data.Length > 0 && Interlocked.Add(ref _bytesNotSent, data.Length) == data.Length)
        {
            ApplicationLogger.Log(LogCategory.Network, LogLevel.Info, "LinePrinterConnection",
                $"a line printer receives only: {data.Length} bytes typed in its tab were not sent (later ones are counted, not logged)");
        }

        return Task.CompletedTask;
    }

    /// <inheritdoc/>
    public async Task DisconnectAsync()
    {
        if (Status == ConnectionStatus.Disconnected)
            return;

        SetStatus(ConnectionStatus.Disconnecting);
        _receiveCts?.Cancel();

        // Close the stream first so a pending read returns, then wait for the loop: the order that
        // cannot hang (ReceiveLoopShutdown).
        NetworkStream? stream = _stream;
        await ReceiveLoopShutdown.StopAsync(_receiveTask, () => stream?.Dispose(), 2000).ConfigureAwait(false);
        _client?.Dispose();
        _stream = null;
        _client = null;
        _receiveTask = null;
        SetStatus(ConnectionStatus.Disconnected);
    }

    /// <inheritdoc/>
    public void Dispose()
    {
        _receiveCts?.Cancel();
        _stream?.Dispose();
        _client?.Dispose();
        _receiveCts?.Dispose();
        _stream = null;
        _client = null;
    }

    private async Task ReceiveLoopAsync(NetworkStream stream, CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];
        try
        {
            while (!cancellationToken.IsCancellationRequested)
            {
                int read = await stream.ReadAsync(buffer, cancellationToken).ConfigureAwait(false);
                if (read == 0)
                {
                    // Hercules closed the socket: the printer was detached or Hercules stopped.
                    ApplicationLogger.Log(LogCategory.Network, LogLevel.Info, "LinePrinterConnection",
                        "Read 0 bytes - connection closed by Hercules");
                    break;
                }

                if (ApplicationLogger.IsEnabled(LogCategory.Network, LogLevel.Trace))
                {
                    var raw = new byte[read];
                    Array.Copy(buffer, raw, read);
                    ApplicationLogger.Log(LogCategory.Network, LogLevel.Trace, "LinePrinterConnection", $"read {read} bytes", raw);
                }

                DataReceived?.Invoke(new ReadOnlyMemory<byte>(buffer, 0, read));
            }

            if (!cancellationToken.IsCancellationRequested && Status == ConnectionStatus.Connected)
            {
                SetStatus(ConnectionStatus.Disconnected);
            }
        }
        catch (OperationCanceledException)
        {
            // Disconnect asked for it.
        }
        catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is SocketException)
        {
            if (!cancellationToken.IsCancellationRequested)
            {
                SetStatus(ConnectionStatus.Disconnected);
                ErrorOccurred?.Invoke(new IOException("Line printer connection lost: " + ex.Message, ex));
            }
        }
    }

    private void SetStatus(ConnectionStatus status)
    {
        if (Status == status) return;
        Status = status;
        StatusChanged?.Invoke(status);
    }
}
