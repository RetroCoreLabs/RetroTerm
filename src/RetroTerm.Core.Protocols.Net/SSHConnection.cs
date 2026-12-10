//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Renci.SshNet;
using Renci.SshNet.Common;
using RetroTerm.Core.Protocols;

namespace RetroTerm.Core.Protocols.Net;

/// <summary>
/// SSH protocol connection implementation using SSH.NET library.
/// Supports both password and key-based authentication.
/// </summary>
public class SSHConnection : IConnection
{
    private readonly string _host;
    private readonly int _port;
    private string _username;
    private string? _password;
    private readonly string? _privateKeyPath;
    private SshClient? _client;
    private ShellStream? _stream;
    private ConnectionStatus _status;
    private CancellationTokenSource? _receiveCts;
    private Task? _receiveTask;

    /// <summary>
    /// Gets or sets the terminal type to announce (e.g., "vt100", "vt220", "xterm-256color")
    /// </summary>
    public string TerminalType { get; set; } = "vt100";

    /// <summary>
    /// Gets or sets the terminal size (columns x rows)
    /// </summary>
    public (int Columns, int Rows) TerminalSize { get; set; } = (80, 24);

    /// <summary>
    /// Gets or sets the host key validation callback.
    /// If null, all host keys are accepted (INSECURE!).
    /// </summary>
    public Func<string, byte[], bool>? HostKeyValidation { get; set; }

    public ConnectionStatus Status
    {
        get => _status;
        private set
        {
            if (_status != value)
            {
                _status = value;
                StatusChanged?.Invoke(value);
            }
        }
    }

    public bool IsConnected => Status == ConnectionStatus.Connected;

    public string ConnectionType => "SSH";

    public string Description => $"SSH://{_username}@{_host}:{_port}";

    public event Action<ReadOnlyMemory<byte>>? DataReceived;
    public event Action<ConnectionStatus>? StatusChanged;
    public event Action<Exception>? ErrorOccurred;

    /// <summary>
    /// Creates an SSH connection with password authentication.
    /// Username and password can be null and set later via SetCredentials before connecting.
    /// </summary>
    public SSHConnection(string host, int port, string? username, string? password)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _port = port;
        _username = username ?? "";
        _password = password;
        _status = ConnectionStatus.Disconnected;
    }

    /// <summary>
    /// Sets credentials after construction (for in-terminal prompting).
    /// </summary>
    public void SetCredentials(string username, string password)
    {
        _username = username;
        _password = password;
    }

    /// <summary>
    /// The folder the default key files are looked for in when there is no password; null means
    /// the user's own .ssh folder (SshDefaultKeys.DefaultFolder). Tests point it elsewhere.
    /// </summary>
    public string? DefaultKeyFolder { get; set; }

    /// <summary>
    /// True when the user has default key files this connection can offer instead of a password.
    /// </summary>
    /// <remarks>
    /// The window reads this to try a key login before it shows its password prompt.
    /// </remarks>
    public bool HasDefaultKeys => TryLoadDefaultKeys(out _);

    /// <summary>
    /// Loads the default key files that can be opened without a passphrase.
    /// </summary>
    /// <param name="keys">
    /// The keys that loaded, in offering order.
    /// </param>
    /// <returns>
    /// True when at least one key loaded.
    /// </returns>
    /// <remarks>
    /// A key that needs a passphrase, or a file SSH.NET cannot read, is left out, as OpenSSH
    /// leaves out a key it cannot use; if none is left the caller falls back to a password.
    /// </remarks>
    private bool TryLoadDefaultKeys(out PrivateKeyFile[] keys)
    {
        var paths = SshDefaultKeys.Find(DefaultKeyFolder);
        var loaded = new System.Collections.Generic.List<PrivateKeyFile>(paths.Count);
        for (int i = 0; i < paths.Count; i++)
        {
            try
            {
                loaded.Add(new PrivateKeyFile(paths[i]));
            }
            catch (SshPassPhraseNullOrEmptyException)
            {
                // Needs a passphrase, which there is no way to ask for here.
            }
            catch (SshException)
            {
                // A format SSH.NET does not read.
            }
            catch (InvalidOperationException)
            {
                // A file SSH.NET does not recognise as a key.
            }
        }

        keys = loaded.ToArray();
        return keys.Length > 0;
    }

    /// <summary>
    /// Creates an SSH connection with key-based authentication
    /// </summary>
    public SSHConnection(string host, int port, string username, string privateKeyPath, string? passphrase)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        _port = port;
        _username = username ?? throw new ArgumentNullException(nameof(username));
        _privateKeyPath = privateKeyPath ?? throw new ArgumentNullException(nameof(privateKeyPath));
        _password = passphrase; // Used as passphrase for private key
        _status = ConnectionStatus.Disconnected;
    }

    /// <summary>
    /// Finds which address of <paramref name="host"/> answers on <paramref name="port"/>, by
    /// connecting with <see cref="TcpConnector"/> (IPv6 and IPv4 tried together, RFC 8305), and
    /// returns that address as text for SSH.NET to connect to.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The cost: the host sees one extra TCP connection that is opened and closed before any SSH
    /// data is sent (an SSH server logs it as a connection closed before the banner). SSH.NET then
    /// connects again, straight to the address that answered, so it never waits on one that
    /// refuses. An IP literal is returned unchanged without a probe.
    /// </para>
    /// </remarks>
    /// <param name="host">
    /// The host name or IP address literal the user gave.
    /// </param>
    /// <param name="port">
    /// The SSH port.
    /// </param>
    /// <param name="cancellationToken">
    /// Cancels the resolve and the connect attempts.
    /// </param>
    /// <returns>
    /// The IP address that answered, as text.
    /// </returns>
    internal static async Task<string> ResolveAnsweringAddressAsync(string host, int port, CancellationToken cancellationToken)
    {
        if (System.Net.IPAddress.TryParse(host, out _))
            return host;

        using var probe = await TcpConnector.ConnectAsync(host, port, cancellationToken).ConfigureAwait(false);
        var remote = (System.Net.IPEndPoint)probe.RemoteEndPoint!;
        System.Net.IPAddress ip = remote.Address;
        if (ip.IsIPv4MappedToIPv6)
            ip = ip.MapToIPv4();
        return ip.ToString();
    }

    public async Task ConnectAsync(CancellationToken cancellationToken = default)
    {
        if (Status != ConnectionStatus.Disconnected)
            throw new InvalidOperationException($"Cannot connect in state: {Status}");

        if (string.IsNullOrEmpty(_username))
            throw new InvalidOperationException("Username must be set before connecting");

        Status = ConnectionStatus.Connecting;

        try
        {
            // Create authentication method
            AuthenticationMethod authMethod;
            if (!string.IsNullOrEmpty(_privateKeyPath))
            {
                // Key-based authentication
                var keyFile = !string.IsNullOrEmpty(_password)
                    ? new PrivateKeyFile(_privateKeyPath, _password)
                    : new PrivateKeyFile(_privateKeyPath);
                authMethod = new PrivateKeyAuthenticationMethod(_username, keyFile);
            }
            else if (string.IsNullOrEmpty(_password) && TryLoadDefaultKeys(out var defaultKeys))
            {
                // No password: the user's own key files, as OpenSSH's ssh offers them
                // (SshDefaultKeys). SSH.NET tries each key in turn.
                authMethod = new PrivateKeyAuthenticationMethod(_username, defaultKeys);
            }
            else
            {
                // Password authentication
                authMethod = new PasswordAuthenticationMethod(_username, _password ?? "");
            }

            // BUGS.md B12: SSH.NET opens its own socket from the host name and tries the
            // addresses one after the other, so "localhost" against an IPv4-only listener waited
            // about 2 s for Windows to report the refused ::1. SSH.NET 2026.0.0 has no public way
            // to take a socket connected elsewhere, so the address that answers is found here with
            // the same IPv6+IPv4 race every other connection uses, and SSH.NET is given that IP.
            string address = await ResolveAnsweringAddressAsync(_host, _port, cancellationToken).ConfigureAwait(false);
            var connectionInfo = new ConnectionInfo(address, _port, _username, authMethod);

            // Create and connect SSH client
            _client = new SshClient(connectionInfo);

            // Set up host key validation if provided
            if (HostKeyValidation != null)
            {
                _client.HostKeyReceived += (sender, e) =>
                {
                    e.CanTrust = HostKeyValidation(_host, e.HostKey);
                };
            }

            await Task.Run(() => _client.Connect());

            if (!_client.IsConnected)
            {
                throw new IOException("SSH connection failed");
            }

            // Create shell stream with terminal settings
            _stream = _client.CreateShellStream(
                TerminalType,
                (uint)TerminalSize.Columns,
                (uint)TerminalSize.Rows,
                (uint)TerminalSize.Columns * 8, // Width in pixels (estimate)
                (uint)TerminalSize.Rows * 16,   // Height in pixels (estimate)
                1024 * 1024); // 1MB buffer

            Status = ConnectionStatus.Connected;

            // Start receive loop
            _receiveCts = new CancellationTokenSource();
            _receiveTask = ReceiveLoopAsync(_receiveCts.Token);
        }
        catch (SshAuthenticationException ex)
        {
            Status = ConnectionStatus.Disconnected;
            throw new UnauthorizedAccessException("SSH authentication failed", ex);
        }
        catch (Exception ex)
        {
            Status = ConnectionStatus.Disconnected;
            _client?.Dispose();
            _client = null;
            throw new IOException($"Failed to connect to {_host}:{_port}", ex);
        }
    }

    public async Task DisconnectAsync()
    {
        if (Status == ConnectionStatus.Disconnected)
            return;

        Status = ConnectionStatus.Disconnecting;

        try
        {
            // Stop receive loop. Cancelling the token is NOT enough: the loop is inside
            // ShellStream.ReadAsync(buffer, 0, count, token), which is System.IO.Stream's and looks
            // at the token once, before it starts. On an idle session that read never returns, and
            // this method used to wait for it BEFORE closing the stream - for ever. So the stream
            // and the client are closed first (ReceiveLoopShutdown), which is what ends the read,
            // and the wait after that is bounded. See ReceiveLoopShutdown for the whole story.
            _receiveCts?.Cancel();
            await ReceiveLoopShutdown.StopAsync(_receiveTask, () =>
            {
                _stream?.Dispose();
                _client?.Disconnect();
            }, ReceiveLoopShutdownTimeoutMs);

            _stream = null;
            _client?.Dispose();
            _client = null;
        }
        finally
        {
            Status = ConnectionStatus.Disconnected;
            _receiveCts?.Dispose();
            _receiveCts = null;
            _receiveTask = null;
        }
    }

    public async Task SendAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        if (!IsConnected || _stream == null)
            throw new InvalidOperationException("Not connected");

        try
        {
            // SSH.NET's ShellStream.WriteAsync can hang indefinitely in some scenarios
            // Use synchronous Write() wrapped in Task.Run to prevent deadlocks
            await Task.Run(() =>
            {
                _stream.Write(data.Span);
                _stream.Flush();
            }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke(new IOException("Failed to send data", ex));
            throw;
        }
    }

    /// <summary>
    /// Resizes the terminal window and tells the server.
    /// </summary>
    /// <param name="columns">
    /// New width in character cells.
    /// </param>
    /// <param name="rows">
    /// New height in character cells.
    /// </param>
    public void ResizeTerminal(int columns, int rows)
    {
        if (_stream == null)
            throw new InvalidOperationException("Not connected");

        TerminalSize = (columns, rows);
        SendWindowChange();
    }

    /// <summary>
    /// Records the new terminal size for this session and tells the server with an SSH
    /// <c>window-change</c> channel request (RFC 4254 section 6.7).
    /// </summary>
    /// <remarks>
    /// <para><b>The far end is told</b></para>
    /// SSH.NET's <c>ShellStream.ChangeWindowSize</c> sends the request. Until 28 November 2026 this
    /// only kept the size, with a comment saying the SSH.NET build had no way to send one; the
    /// 2026.0.0 build referenced here has it, so a program already running now hears the resize.
    /// With no stream yet (a window dragged before anything is connected) the size is only kept,
    /// and the shell is opened with it.
    /// Unlike <see cref="ResizeTerminal"/> this does not throw when there is no stream. A window
    /// being dragged before anything is connected is ordinary, not an error.
    /// </remarks>
    /// <param name="columns">
    /// New width in character cells.
    /// </param>
    /// <param name="rows">
    /// New height in character cells.
    /// </param>
    /// <param name="cancellationToken">
    /// Unused; the request is one message, sent before this returns.
    /// </param>
    /// <returns>
    /// A completed task.
    /// </returns>
    public Task ResizeTerminalAsync(int columns, int rows, CancellationToken cancellationToken = default)
    {
        TerminalSize = (columns, rows);
        if (_stream != null && IsConnected)
        {
            SendWindowChange();
        }
        return Task.CompletedTask;
    }

    // Sends TerminalSize as a window-change request. The pixel sizes are the same 8 by 16 per
    // cell estimate the shell is opened with (CreateShellStream above); RFC 4254 lets a client
    // send 0 when it does not know them, and the estimate is what this connection already says.
    private void SendWindowChange()
    {
        var stream = _stream;
        if (stream == null) return;

        try
        {
            stream.ChangeWindowSize(
                (uint)TerminalSize.Columns,
                (uint)TerminalSize.Rows,
                (uint)TerminalSize.Columns * 8,
                (uint)TerminalSize.Rows * 16);
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke(new IOException("Failed to resize terminal", ex));
        }
    }

    private async Task ReceiveLoopAsync(CancellationToken cancellationToken)
    {
        var buffer = new byte[4096];

        try
        {
            while (!cancellationToken.IsCancellationRequested && _stream != null && _stream.CanRead)
            {
                try
                {
                    var bytesRead = await _stream.ReadAsync(buffer, 0, buffer.Length, cancellationToken);

                    if (bytesRead == 0)
                    {
                        // Connection closed
                        break;
                    }

                    // Fire data received event
                    var data = new byte[bytesRead];
                    Array.Copy(buffer, data, bytesRead);
                    DataReceived?.Invoke(data);
                }
                catch (SshConnectionException)
                {
                    // Connection lost
                    break;
                }
            }

            // Connection closed
            if (!cancellationToken.IsCancellationRequested && Status == ConnectionStatus.Connected)
            {
                Status = ConnectionStatus.Disconnected;
            }
        }
        catch (OperationCanceledException)
        {
            // Expected when disconnecting
        }
        catch (Exception ex)
        {
            // A deliberate disconnect closes the stream under this loop, which makes the pending
            // read throw. That is how it ends, not an error to tell the user about.
            if (cancellationToken.IsCancellationRequested)
            {
                return;
            }

            ErrorOccurred?.Invoke(ex);
            Status = ConnectionStatus.Disconnected;
        }
    }

    /// <summary>
    /// How long a disconnect waits for the receive loop after the stream has been closed under it.
    /// </summary>
    private const int ReceiveLoopShutdownTimeoutMs = 2000;

    public void Dispose()
    {
        DisconnectAsync().Wait();
    }
}

