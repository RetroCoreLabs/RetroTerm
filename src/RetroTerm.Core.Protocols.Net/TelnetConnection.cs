//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Protocols;

namespace RetroTerm.Core.Protocols.Net;

/// <summary>
/// Telnet protocol implementation (RFC 854)
/// Supports basic Telnet commands and option negotiation
/// </summary>
public class TelnetConnection : IConnection, IBreakConnection, ITlsConnection, IKeepaliveConnection
{
    // A plain socket rather than a TcpClient: TcpConnector picks it from every address the host
    // name resolves to (BUGS.md B12), and TcpClient cannot adopt a socket connected elsewhere.
    private Socket? _client;
    // The socket's stream, or the TLS stream on top of it (TlsTransport) when UseTls is on.
    private Stream? _stream;
    private CancellationTokenSource? _receiveCts;

    // One write at a time. The receive loop answers negotiation while the session sends typed
    // data, and the two used to write to the stream at the same moment. A NetworkStream put up
    // with that; an SslStream throws NotSupportedException on a second write while one is still
    // running, and two TLS records written at once would be mixed on the wire.
    private readonly SemaphoreSlim _writeLock = new SemaphoreSlim(1, 1);

    // What the current TLS connection agreed; null when not connected or not TLS.
    private TlsSessionInfo? _tls;
    private Task? _receiveTask;

    private readonly string _host;
    private readonly int _port;

    // Telnet protocol constants (RFC 854)
    private const byte IAC = 255;  // Interpret As Command
    private const byte DONT = 254; // Don't do option
    private const byte DO = 253;   // Do option
    private const byte WONT = 252; // Won't do option
    private const byte WILL = 251; // Will do option
    private const byte SB = 250;   // Subnegotiation begin
    private const byte SE = 240;   // Subnegotiation end
    private const byte BRK = 243;  // Break (RFC 854): the Break or Attention key

    // Telnet options (RFC 854, 1073, 1091, 1096)
    private const byte ECHO = 1;           // RFC 857
    private const byte SUPPRESS_GO_AHEAD = 3; // RFC 858
    private const byte TERMINAL_TYPE = 24; // RFC 1091
    private const byte TERMINAL_TYPE_SEND = 1; // RFC 1091: the server requests the terminal type
    private const byte NAWS = 31;          // RFC 1073 - Negotiate About Window Size
    private const byte TERMINAL_SPEED = 32; // RFC 1079
    private const byte LINEMODE = 34;      // RFC 1184

    public ConnectionStatus Status { get; private set; }
    public string ConnectionType => "Telnet";
    public string Description { get; }

    public event Action<ConnectionStatus>? StatusChanged;
    public event Action<ReadOnlyMemory<byte>>? DataReceived;
    public event Action<Exception>? ErrorOccurred;

    /// <summary>
    /// Gets or sets the terminal type to report (default: "VT100")
    /// </summary>
    public string TerminalType { get; set; } = "VT100";

    /// <summary>
    /// Gets or sets the terminal window size (width, height)
    /// </summary>
    public (int Width, int Height) WindowSize { get; set; } = (80, 24);

    /// <summary>
    /// True once the server has asked for window sizes (IAC DO NAWS) and this side has agreed.
    /// </summary>
    /// <remarks>
    /// DO NOT CHANGE THIS BACK to sending the size at connect or on every resize. The order is fixed
    /// by the standards:
    /// RFC 855: "first, both parties agree to "discuss" the parameter(s) and, second, the
    /// "discussion" takes place." and "Once both parties have agreed to use the option,
    /// subnegotiation takes place by using the command SB".
    /// RFC 1073: "If the client and server agree, the client may then send a subnegotiation to
    /// convey the window size." Its example 1 is DO NAWS, WILL NAWS, SB NAWS.
    /// So a resize before the agreement, or on a server that refused it with DONT, sends nothing.
    /// Until 28 November 2026 every resize sent IAC SB NAWS to any connected server, asked or not.
    /// Some servers do not survive that: SunOS 4.1.4's in.telnetd never starts login, and the
    /// window stays empty with the connection open. Measured on 29 December 2026: 6 of 6
    /// connections that sent the size first hung, 6 of 6 without it got "login:".
    /// The test is AResizeSendsNawsOnlyAfterTheServerAskedAndAfterTheWill.
    /// </remarks>
    private volatile bool _nawsAgreed;

    /// <summary>
    /// True once the server has sent IAC DO TERMINAL-TYPE and this side has answered WILL.
    /// </summary>
    /// <remarks>
    /// DO NOT CHANGE THIS BACK to sending the type together with the WILL. RFC 1091: "Terminal
    /// type information may not be sent spontaneously, but only in response to a request." The
    /// request is IAC SB TERMINAL-TYPE SEND IAC SE, and every request gets an answer. Until
    /// 29 December 2026 the type went out right after the WILL and the request was not answered.
    /// The tests are in TelnetNegotiationOrderTests.
    /// </remarks>
    private bool _terminalTypeAgreed;

    /// <summary>
    /// Gets a value indicating whether the connection is TLS from its first byte.
    /// </summary>
    public bool UseTls { get; }

    /// <summary>
    /// Gets a value indicating whether a certificate that fails the check is accepted.
    /// </summary>
    public bool AcceptInvalidCertificate { get; }

    /// <summary>
    /// Gets a value indicating whether TLS starts by telnet STARTTLS (option 46) rather than from
    /// the first byte.
    /// </summary>
    public bool StartTls { get; }

    /// <summary>
    /// Gets what the current TLS connection agreed, or null when not connected or not TLS.
    /// </summary>
    public TlsSessionInfo? Tls => _tls;

    /// <summary>
    /// Gets the telnet keepalive (IAC NOP every so many seconds while connected; off at 0).
    /// It runs while the status is Connected and stops on any other status.
    /// </summary>
    public TelnetKeepalive Keepalive { get; }

    public TelnetConnection(string host, int port = 23)
        : this(host, port, useTls: false, acceptInvalidCertificate: false)
    {
    }

    /// <summary>
    /// Creates a telnet connection that may run inside TLS from its first byte (implicit TLS, as
    /// telnet on port 992 does; TlsTransport). Nothing happens until ConnectAsync.
    /// </summary>
    /// <param name="host">
    /// Host name or address; with TLS, also the name the certificate is checked against.
    /// </param>
    /// <param name="port">
    /// TCP port.
    /// </param>
    /// <param name="useTls">
    /// True to run the whole telnet conversation inside TLS.
    /// </param>
    /// <param name="acceptInvalidCertificate">
    /// With TLS: true to go on with a certificate that fails the check. Ignored without TLS.
    /// </param>
    public TelnetConnection(string host, int port, bool useTls, bool acceptInvalidCertificate)
        : this(host, port, useTls, acceptInvalidCertificate, TelnetKeepalive.Off)
    {
    }

    /// <summary>
    /// Creates a telnet connection that may run inside TLS and may send a keepalive. Nothing
    /// happens until ConnectAsync.
    /// </summary>
    /// <param name="host">
    /// Host name or address; with TLS, also the name the certificate is checked against.
    /// </param>
    /// <param name="port">
    /// TCP port.
    /// </param>
    /// <param name="useTls">
    /// True to run the whole telnet conversation inside TLS.
    /// </param>
    /// <param name="acceptInvalidCertificate">
    /// With TLS: true to go on with a certificate that fails the check. Ignored without TLS.
    /// </param>
    /// <param name="keepaliveSeconds">
    /// Seconds between telnet NOPs while connected (TelnetKeepalive); 0 for none.
    /// </param>
    public TelnetConnection(string host, int port, bool useTls, bool acceptInvalidCertificate, int keepaliveSeconds)
        : this(host, port, useTls, acceptInvalidCertificate, keepaliveSeconds, startTls: false)
    {
    }

    /// <summary>
    /// Creates a telnet connection that may use TLS, from the first byte or by STARTTLS, and may
    /// send a keepalive. Nothing happens until ConnectAsync.
    /// </summary>
    /// <param name="host">
    /// Host name or address; with TLS, also the name the certificate is checked against.
    /// </param>
    /// <param name="port">
    /// TCP port.
    /// </param>
    /// <param name="useTls">
    /// True to run the telnet conversation inside TLS.
    /// </param>
    /// <param name="acceptInvalidCertificate">
    /// With TLS: true to go on with a certificate that fails the check. Ignored without TLS.
    /// </param>
    /// <param name="keepaliveSeconds">
    /// Seconds between telnet NOPs while connected (TelnetKeepalive); 0 for none.
    /// </param>
    /// <param name="startTls">
    /// With TLS: true to start as plain telnet and switch to TLS by telnet STARTTLS (option 46,
    /// TlsTransport.StartTlsAsync) before anything else is negotiated; false for TLS from the
    /// first byte. Ignored without TLS.
    /// </param>
    public TelnetConnection(string host, int port, bool useTls, bool acceptInvalidCertificate, int keepaliveSeconds, bool startTls)
    {
        StartTls = useTls && startTls;
        // The keepalive writes through WriteAsync, the one write path, so a NOP never lands in
        // the middle of another block (and never as a second write on a TLS stream).
        Keepalive = new TelnetKeepalive(keepaliveSeconds, bytes => WriteAsync(bytes, CancellationToken.None), OnKeepaliveFailed);
        UseTls = useTls;
        AcceptInvalidCertificate = useTls && acceptInvalidCertificate;
        if (string.IsNullOrWhiteSpace(host))
            throw new ArgumentException("Host cannot be empty", nameof(host));
        if (port <= 0 || port > 65535)
            throw new ArgumentException("Port must be between 1 and 65535", nameof(port));

        _host = host;
        _port = port;
        Description = $"{host}:{port}";
        Status = ConnectionStatus.Disconnected;
    }

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (Status != ConnectionStatus.Disconnected)
            throw new InvalidOperationException($"Cannot connect when status is {Status}");

        try
        {
            SetStatus(ConnectionStatus.Connecting);

            // TcpConnector tries IPv6 and IPv4 together (RFC 8305), so "localhost" against a host
            // that listens on IPv4 only no longer waits ~2 s for the refused ::1 attempt (B12).
            Socket socket = await TcpConnector.ConnectAsync(_host, _port, cancellationToken);
            _tls = null;
            if (UseTls)
            {
                // Implicit TLS: the handshake comes before any telnet byte, so the whole
                // negotiation runs inside it. On a refused certificate the socket is closed.
                // STARTTLS: plain telnet first, agreeing the switch (option 46), then the same
                // handshake on the same socket. It runs before the receive loop starts and before
                // Connected, so nothing else is written in between; the telnet options are all
                // negotiated afresh inside TLS, as the draft's section 3.1 item 6 resets them.
                (Stream tlsStream, TlsSessionInfo info) = StartTls
                    ? await TlsTransport.StartTlsAsync(socket, _host, _port, AcceptInvalidCertificate, TlsTransport.StartTlsAnswerTime, cancellationToken)
                    : await TlsTransport.AuthenticateAsync(socket, _host, _port, AcceptInvalidCertificate, cancellationToken);
                _client = socket;
                _stream = tlsStream;
                _tls = info;
                ApplicationLogger.Log(LogCategory.Network, info.Verified ? LogLevel.Info : LogLevel.Warn, "TelnetConnection",
                    "TLS to " + Description + ": " + info.Describe());
            }
            else
            {
                _client = socket;
                _stream = new NetworkStream(socket, ownsSocket: true);
            }
            _nawsAgreed = false;

            // Start receive loop
            _receiveCts = new CancellationTokenSource();
            _receiveTask = ReceiveLoopAsync(_receiveCts.Token);

            SetStatus(ConnectionStatus.Connected);
        }
        catch (Exception ex)
        {
            SetStatus(ConnectionStatus.Error);
            ErrorOccurred?.Invoke(ex);
            throw;
        }
    }

    public async Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        if (Status != ConnectionStatus.Connected || _stream == null)
            throw new InvalidOperationException($"Cannot send when status is {Status}");

        try
        {
            // Escape IAC bytes (send IAC IAC for literal IAC)
            var escaped = EscapeIAC(data.Span);

            // One line per write, at Trace. The decoded view of these bytes comes from the
            // Protocol Monitor; this only records that they reached the socket. The IAC-escaped
            // length is included because a differing length is the one interesting fact here.
            if (ApplicationLogger.IsEnabled(LogCategory.Network, LogLevel.Trace))
            {
                ApplicationLogger.Log(LogCategory.Network, LogLevel.Trace, "TelnetConnection",
                    escaped.Length == data.Length
                        ? $"write {data.Length} bytes"
                        : $"write {data.Length} bytes ({escaped.Length} after IAC escaping)",
                    escaped);
            }

            await WriteAsync(escaped, cancellationToken);
        }
        catch (Exception ex)
        {
            ApplicationLogger.Log(LogCategory.Network, LogLevel.Error, "TelnetConnection",
                $"SendAsync failed: {ex.Message}");
            SetStatus(ConnectionStatus.Error);
            ErrorOccurred?.Invoke(ex);
            throw;
        }
    }

    /// <summary>
    /// Sends the telnet BREAK command, IAC BRK (RFC 854: "NVT character BRK", the Break or
    /// Attention key). Nothing is sent when the connection is not open.
    /// </summary>
    public void SendBreak()
    {
        var stream = _stream;
        if (Status != ConnectionStatus.Connected || stream == null)
        {
            ApplicationLogger.Log(LogCategory.Network, LogLevel.Warn, "TelnetConnection",
                $"Break not sent: the connection is {Status}");
            return;
        }

        ReadOnlySpan<byte> command = stackalloc byte[] { IAC, BRK };
        ApplicationLogger.Log(LogCategory.Network, LogLevel.Trace, "TelnetConnection", "write IAC BRK");
        _writeLock.Wait();
        try
        {
            stream.Write(command);
            stream.Flush();
        }
        finally
        {
            _writeLock.Release();
        }
    }

    public async Task DisconnectAsync()
    {
        if (Status == ConnectionStatus.Disconnected)
            return;

        SetStatus(ConnectionStatus.Disconnecting);

        // Stop receive loop
        _receiveCts?.Cancel();

        if (_receiveTask != null)
        {
            try
            {
                await _receiveTask;
            }
            catch (OperationCanceledException)
            {
                // Expected
            }
        }

        // Close connection
        _stream?.Close();
        _client?.Close();

        _stream = null;
        _client = null;
        _tls = null;

        SetStatus(ConnectionStatus.Disconnected);
    }

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        var buffer = new byte[8192];
        var dataBuffer = new byte[8192];
        int dataLength = 0;

        // Bytes at the start of the buffer from the last read: a telnet command that had not all
        // arrived. TCP keeps no message borders, so a command can be split between any two bytes.
        // Until 29 December 2026 the first part was dropped or shown on the screen.
        int kept = 0;

        ApplicationLogger.Log(LogCategory.Network, LogLevel.Info, "TelnetConnection", "Receive loop started");

        try
        {
            while (!cancellationToken.IsCancellationRequested && _stream != null)
            {
                // NOTE: the old "Waiting for data from stream..." line was emitted once per
                // iteration and carried no information - it just doubled the log volume.
                var newBytes = await _stream.ReadAsync(buffer.AsMemory(kept), cancellationToken);
                if (newBytes == 0)
                {
                    // Connection closed by remote host
                    ApplicationLogger.Log(LogCategory.Network, LogLevel.Info, "TelnetConnection",
                        "Read 0 bytes - connection closed by remote host");
                    break;
                }

                // Raw socket read, at Trace. This is the ONLY place the on-the-wire bytes
                // (still IAC-escaped) are dumped.
                if (ApplicationLogger.IsEnabled(LogCategory.Network, LogLevel.Trace))
                {
                    var raw = new byte[newBytes];
                    Array.Copy(buffer, kept, raw, 0, newBytes);
                    ApplicationLogger.Log(LogCategory.Network, LogLevel.Trace, "TelnetConnection",
                        $"read {newBytes} bytes", raw);
                }

                // The bytes to go through now, and the unfinished command after them, which waits
                // for the next read. A command that fills the whole buffer without its end cannot
                // be finished: it goes through as it is, so the connection carries on.
                int available = kept + newBytes;
                int bytesRead = CompleteLength(buffer, available);
                if (bytesRead == 0 && available == buffer.Length)
                {
                    bytesRead = available;
                }

                // Process telnet protocol and extract data
                for (int i = 0; i < bytesRead; i++)
                {
                    var b = buffer[i];

                    if (b == IAC && i + 1 < bytesRead)
                    {
                        // Telnet command sequence
                        i++; // Move to next byte
                        var cmd = buffer[i];

                        if (cmd == IAC)
                        {
                            // Escaped IAC (literal 255)
                            dataBuffer[dataLength++] = IAC;
                        }
                        else if (cmd == WILL || cmd == WONT || cmd == DO || cmd == DONT)
                        {
                            // Option negotiation (3-byte sequence)
                            if (i + 1 < bytesRead)
                            {
                                i++; // Move to option byte
                                var option = buffer[i];
                                await HandleOptionNegotiation(cmd, option, cancellationToken);
                            }
                        }
                        else if (cmd == SB)
                        {
                            // Subnegotiation (IAC SB option ... IAC SE)
                            var sbStart = i + 1;
                            var sbEnd = FindSubnegotiationEnd(buffer, sbStart, bytesRead);
                            if (sbEnd > 0)
                            {
                                // RFC 1091: IAC SB TERMINAL-TYPE SEND IAC SE is the request for the
                                // terminal type, and the only time it is sent.
                                if (_terminalTypeAgreed && sbEnd - sbStart == 3
                                    && buffer[sbStart] == TERMINAL_TYPE && buffer[sbStart + 1] == TERMINAL_TYPE_SEND)
                                {
                                    await SendTerminalType(cancellationToken);
                                }
                                i = sbEnd; // Skip to end of subnegotiation
                            }
                        }
                        // Other commands (SE, etc.) are ignored or handled above
                    }
                    else
                    {
                        // Regular data
                        dataBuffer[dataLength++] = b;
                    }

                    // Flush data buffer when full or at end of received data
                    if (dataLength >= dataBuffer.Length - 1 || i == bytesRead - 1)
                    {
                        if (dataLength > 0)
                        {
                            // The de-escaped payload is traced by TerminalSession, which is the
                            // single RX feed point. Re-dumping it here (and again after the
                            // event fired) is what produced the duplicated log.
                            DataReceived?.Invoke(new ReadOnlyMemory<byte>(dataBuffer, 0, dataLength));
                            dataLength = 0;
                        }
                    }
                }

                kept = available - bytesRead;
                Array.Copy(buffer, bytesRead, buffer, 0, kept);
            }

            // Normal exit from receive loop - connection was closed by remote host
            if (!cancellationToken.IsCancellationRequested && Status == ConnectionStatus.Connected)
            {
                SetStatus(ConnectionStatus.Disconnected);
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when disconnecting
        }
        catch (IOException)
        {
            // Connection lost
            SetStatus(ConnectionStatus.Disconnected);
            ErrorOccurred?.Invoke(new IOException("Connection lost"));
        }
        catch (Exception ex)
        {
            SetStatus(ConnectionStatus.Disconnected);
            ErrorOccurred?.Invoke(ex);
        }
    }

    private async Task HandleOptionNegotiation(byte command, byte option, CancellationToken cancellationToken)
    {
        // Respond to option negotiations
        byte[] response;

        switch (command)
        {
            case WILL:
                // Server wants to enable an option
                if (option == ECHO || option == SUPPRESS_GO_AHEAD)
                {
                    // Accept ECHO and SUPPRESS_GO_AHEAD
                    response = new byte[] { IAC, DO, option };
                }
                else
                {
                    // Reject other options
                    response = new byte[] { IAC, DONT, option };
                }
                break;

            case DO:
                // Server wants us to enable an option
                if (option == TERMINAL_TYPE || option == NAWS)
                {
                    // Accept TERMINAL_TYPE and NAWS. The WILL goes out FIRST, then the
                    // subnegotiation: keep this order, see _nawsAgreed for RFC 855, RFC 1073 and
                    // the server that hangs. Until 28 November 2026 the size subnegotiation was
                    // written before the WILL that agreed to it.
                    response = new byte[] { IAC, WILL, option };
                    await WriteAsync(response, cancellationToken);

                    if (option == TERMINAL_TYPE)
                    {
                        // Only the WILL. The type itself waits for the server's request.
                        _terminalTypeAgreed = true;
                    }
                    else if (option == NAWS)
                    {
                        _nawsAgreed = true;
                        await SendWindowSize(cancellationToken);
                    }

                    return;
                }
                else
                {
                    // Reject other options
                    response = new byte[] { IAC, WONT, option };
                }
                break;

            case WONT:
            case DONT:
                // Server is refusing an option (no response needed typically). A DONT NAWS
                // stops the size reports (RFC 1073).
                if (command == DONT && option == NAWS)
                {
                    _nawsAgreed = false;
                }
                else if (command == DONT && option == TERMINAL_TYPE)
                {
                    _terminalTypeAgreed = false;
                }
                return;

            default:
                return;
        }

        await WriteAsync(response, cancellationToken);
    }

    private async Task SendTerminalType(CancellationToken cancellationToken)
    {
        // RFC 1091: IAC SB TERMINAL_TYPE IS "terminal" IAC SE
        var termBytes = Encoding.ASCII.GetBytes(TerminalType);
        var buffer = new byte[6 + termBytes.Length];
        buffer[0] = IAC;
        buffer[1] = SB;
        buffer[2] = TERMINAL_TYPE;
        buffer[3] = 0; // IS
        Array.Copy(termBytes, 0, buffer, 4, termBytes.Length);
        buffer[4 + termBytes.Length] = IAC;
        buffer[5 + termBytes.Length] = SE;

        await WriteAsync(buffer, cancellationToken);
    }

    private async Task SendWindowSize(CancellationToken cancellationToken)
    {
        // RFC 1073: IAC SB NAWS WIDTH[2] HEIGHT[2] IAC SE
        var buffer = new byte[9];
        buffer[0] = IAC;
        buffer[1] = SB;
        buffer[2] = NAWS;
        buffer[3] = (byte)(WindowSize.Width >> 8);
        buffer[4] = (byte)(WindowSize.Width & 0xFF);
        buffer[5] = (byte)(WindowSize.Height >> 8);
        buffer[6] = (byte)(WindowSize.Height & 0xFF);
        buffer[7] = IAC;
        buffer[8] = SE;

        await WriteAsync(buffer, cancellationToken);
    }

    /// <summary>
    /// Updates the window size and notifies the server (if connected)
    /// </summary>
    public async Task UpdateWindowSizeAsync(int width, int height)
    {
        WindowSize = (width, height);

        // Only once the server has agreed to NAWS; before that the new size is kept and goes out
        // with the agreement. Do not take this check away (see _nawsAgreed).
        if (Status == ConnectionStatus.Connected && _nawsAgreed)
        {
            await SendWindowSize(CancellationToken.None);
        }
    }

    /// <summary>
    /// Tells the server the new size with RFC 1073 NAWS.
    /// </summary>
    /// <remarks>
    /// The interface's wording, forwarding to the Telnet-shaped one above. Both names are kept:
    /// this is what callers use, and <see cref="UpdateWindowSizeAsync"/> is what the Telnet code
    /// and its tests already say.
    /// </remarks>
    /// <param name="columns">
    /// New width in character cells.
    /// </param>
    /// <param name="rows">
    /// New height in character cells.
    /// </param>
    /// <param name="cancellationToken">
    /// Cancels the send.
    /// </param>
    /// <returns>
    /// A task that completes once NAWS has gone out, or immediately when not connected.
    /// </returns>
    public Task ResizeTerminalAsync(int columns, int rows, CancellationToken cancellationToken = default)
        => UpdateWindowSizeAsync(columns, rows);

    // Writes one block and flushes it, one writer at a time (_writeLock). Nothing is written when
    // the connection has gone.
    private async Task WriteAsync(byte[] bytes, CancellationToken cancellationToken)
    {
        await _writeLock.WaitAsync(cancellationToken);
        try
        {
            Stream? stream = _stream;
            if (stream == null)
            {
                return;
            }

            await stream.WriteAsync(bytes, cancellationToken);
            await stream.FlushAsync(cancellationToken);
        }
        finally
        {
            _writeLock.Release();
        }
    }

    // A keepalive NOP could not be written: the line has gone.
    private void OnKeepaliveFailed(Exception ex)
    {
        ApplicationLogger.Log(LogCategory.Network, LogLevel.Warn, "TelnetConnection",
            "keepalive NOP to " + Description + " could not be written: " + ex.Message);
        ErrorOccurred?.Invoke(ex);
    }

    // How many of the bytes can be gone through now: all of them, or up to the IAC of a command
    // whose last byte has not arrived.
    private static int CompleteLength(byte[] buffer, int length)
    {
        for (int i = 0; i < length; i++)
        {
            if (buffer[i] != IAC)
            {
                continue;
            }

            if (i + 1 >= length)
            {
                return i;
            }

            byte command = buffer[i + 1];
            if (command == SB)
            {
                int end = FindSubnegotiationEnd(buffer, i + 2, length);
                if (end < 0)
                {
                    return i;
                }
                i = end;
            }
            else if (command == WILL || command == WONT || command == DO || command == DONT)
            {
                if (i + 2 >= length)
                {
                    return i;
                }
                i += 2;
            }
            else
            {
                i++;
            }
        }
        return length;
    }

    private static int FindSubnegotiationEnd(byte[] buffer, int start, int length)
    {
        for (int i = start; i < length - 1; i++)
        {
            if (buffer[i] == IAC && buffer[i + 1] == SE)
            {
                return i + 1; // Return index of SE
            }
        }
        return -1; // Not found
    }

    private static byte[] EscapeIAC(ReadOnlySpan<byte> data)
    {
        // Count IAC bytes to determine buffer size
        int iacCount = 0;
        for (int i = 0; i < data.Length; i++)
        {
            if (data[i] == IAC)
                iacCount++;
        }

        if (iacCount == 0)
        {
            // No IAC bytes, return as-is
            return data.ToArray();
        }

        // Create buffer with space for escaped IACs
        var result = new byte[data.Length + iacCount];
        int writePos = 0;

        for (int i = 0; i < data.Length; i++)
        {
            result[writePos++] = data[i];
            if (data[i] == IAC)
            {
                result[writePos++] = IAC; // Escape IAC with another IAC
            }
        }

        return result;
    }

    private void SetStatus(ConnectionStatus newStatus)
    {
        if (Status != newStatus)
        {
            Status = newStatus;

            // The keepalive runs exactly while the connection is up: started on Connected,
            // stopped on a disconnect, a remote close or an error.
            if (newStatus == ConnectionStatus.Connected)
            {
                Keepalive.Start();
            }
            else
            {
                Keepalive.Stop();
            }

            StatusChanged?.Invoke(newStatus);
        }
    }

    public void Dispose()
    {
        // Stop the keepalive timer first, whatever the status was.
        Keepalive.Dispose();

        // Cancel receive loop first (don't wait - it can deadlock)
        // Wrap in try-catch because Cancel throws if already disposed
        try { _receiveCts?.Cancel(); } catch (ObjectDisposedException) { }

        // Close stream and client immediately (this unblocks any pending reads)
        try { _stream?.Close(); } catch { }
        try { _client?.Close(); } catch { }

        // Dispose resources
        try { _receiveCts?.Dispose(); } catch { }
        _stream?.Dispose();
        _client?.Dispose();

        SetStatus(ConnectionStatus.Disconnected);
    }
}

