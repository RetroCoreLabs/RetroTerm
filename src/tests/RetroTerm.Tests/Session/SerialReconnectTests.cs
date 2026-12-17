//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;
using System.Threading.Tasks;

using RetroTerm.Core.Protocols;
using RetroTerm.Core.Protocols.Net;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;

using Xunit;

namespace RetroTerm.Tests.Session;

/// <summary>
/// A serial line whose USB adapter goes away and comes back (Ronny, 17 December 2026: "we need to
/// auto re-connect when the usb device/com port reappears without the user having to do
/// anything"). The real SerialConnection runs; only the port itself is a stream the test controls,
/// because a build machine has no serial port and a test cannot unplug one.
/// </summary>
public class SerialReconnectTests
{
    [Fact]
    public async Task AnUnpluggedPortIsOpenedAgainWhenItComesBackAndTheSessionKeepsGoing()
    {
        var line = new FakeSerialConnection("COM11");
        var session = new TerminalSession(new VT100Emulator());
        await session.ConnectAsync(line, T);
        line.Current!.Arrive("ONE ");
        await WaitForAsync(() => line.Received.Contains("ONE"));

        // Unplugged: the port disappears from the list and the pending read fails.
        line.Ports = Array.Empty<string>();
        line.Current.Unplug();
        await WaitForAsync(() => line.Status == ConnectionStatus.Reconnecting);
        Assert.True(line.Current.Released, "the lost port is let go of");
        await Task.Delay(line.ReconnectCheckMs * 3, T);
        Assert.Equal(1, line.Opens);

        // Back: opened again, by itself, and the same session reads from it.
        line.Ports = new[] { "COM11" };
        await WaitForAsync(() => line.Status == ConnectionStatus.Connected);
        Assert.Equal(2, line.Opens);
        line.Current!.Arrive("TWO");
        await WaitForAsync(() => line.Received.Contains("TWO"));
        Assert.True(session.IsConnected);

        await session.DisconnectAsync();
        session.Dispose();
    }

    [Fact]
    public async Task AFailedSendIsALostLineNotAnErrorThatBlocksTheNextConnect()
    {
        var line = new FakeSerialConnection("COM11");
        await line.ConnectAsync(T);
        line.Ports = Array.Empty<string>();
        line.Current!.FailWrites = true;
        await Assert.ThrowsAsync<IOException>(() => line.SendAsync(new byte[] { 0x41 }, T));
        Assert.Equal(ConnectionStatus.Reconnecting, line.Status);
        await Assert.ThrowsAsync<InvalidOperationException>(() => line.SendAsync(new byte[] { 0x42 }, T));

        line.Ports = new[] { "COM11" };
        await WaitForAsync(() => line.Status == ConnectionStatus.Connected);
        await line.SendAsync(new byte[] { 0x43 }, T);
        Assert.Equal("C", line.Current!.Written);
        await line.DisconnectAsync();
    }

    [Fact]
    public async Task APortListedButNotOpenableYetIsTriedAgain()
    {
        var line = new FakeSerialConnection("COM11");
        await line.ConnectAsync(T);
        line.FailNextOpens = 2;
        line.Current!.Unplug();
        await WaitForAsync(() => line.Status == ConnectionStatus.Connected && line.Opens == 2);
        Assert.Equal(0, line.FailNextOpens);
        await line.DisconnectAsync();
    }

    [Fact]
    public async Task DisconnectingWhileWaitingStopsTheWait()
    {
        var line = new FakeSerialConnection("COM11");
        await line.ConnectAsync(T);
        line.Ports = Array.Empty<string>();
        line.Current!.Unplug();
        await WaitForAsync(() => line.Status == ConnectionStatus.Reconnecting);
        await line.DisconnectAsync();
        Assert.Equal(ConnectionStatus.Disconnected, line.Status);

        line.Ports = new[] { "COM11" };
        await Task.Delay(line.ReconnectCheckMs * 4, T);
        Assert.Equal(1, line.Opens);
        Assert.Equal(ConnectionStatus.Disconnected, line.Status);
    }

    [Fact]
    public async Task WithReconnectOffALostLineIsDisconnected()
    {
        var line = new FakeSerialConnection("COM11") { ReconnectWhenLost = false };
        await line.ConnectAsync(T);
        line.Current!.Unplug();
        await WaitForAsync(() => line.Status == ConnectionStatus.Disconnected);
        Assert.True(line.Current.Released);
    }

    private static CancellationToken T => TestContext.Current.CancellationToken;

    private static async Task WaitForAsync(Func<bool> condition)
    {
        DateTime end = DateTime.UtcNow.AddSeconds(5);
        while (!condition())
        {
            Assert.True(DateTime.UtcNow < end, "the condition was not met within 5 seconds");
            await Task.Delay(10, T);
        }
    }

    /// <summary>The real connection with a port the test controls.</summary>
    private sealed class FakeSerialConnection : SerialConnection
    {
        private readonly object _gate = new object();
        private readonly System.Text.StringBuilder _received = new System.Text.StringBuilder();

        public FakeSerialConnection(string port)
            : base(port, 9600)
        {
            ReconnectCheckMs = 20;
            DataReceived += data =>
            {
                lock (_gate)
                {
                    for (int i = 0; i < data.Length; i++) _received.Append((char)data.Span[i]);
                }
            };
        }

        public string[] Ports { get; set; } = { "COM11" };

        public FakeLine? Current { get; private set; }

        public int Opens { get; private set; }

        public int FailNextOpens { get; set; }

        public string Received
        {
            get
            {
                lock (_gate) return _received.ToString();
            }
        }

        protected override Stream OpenPort()
        {
            if (FailNextOpens > 0)
            {
                FailNextOpens--;
                throw new UnauthorizedAccessException("Access to the path 'COM11' is denied.");
            }

            Opens++;
            Current = new FakeLine();
            return Current;
        }

        protected override void ReleasePort()
        {
            Current?.Release();
            base.ReleasePort();
        }

        protected override string[] ListPorts() => Ports;
    }

    /// <summary>A port's stream: reads wait for data, an unplug fails the pending read.</summary>
    private sealed class FakeLine : Stream
    {
        private readonly Queue<byte[]> _incoming = new Queue<byte[]>();
        private readonly object _gate = new object();
        private TaskCompletionSource<int>? _pending;
        private byte[]? _pendingBuffer;
        private int _pendingOffset;
        private Exception? _failure;

        public bool Released { get; private set; }

        public bool FailWrites { get; set; }

        public string Written { get; private set; } = string.Empty;

        public override bool CanRead => true;

        public override bool CanSeek => false;

        public override bool CanWrite => true;

        public override long Length => throw new NotSupportedException();

        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }

        public void Arrive(string text)
        {
            byte[] bytes = System.Text.Encoding.ASCII.GetBytes(text);
            TaskCompletionSource<int>? waiting;
            lock (_gate)
            {
                waiting = _pending;
                if (waiting == null)
                {
                    _incoming.Enqueue(bytes);
                    return;
                }

                _pending = null;
                Array.Copy(bytes, 0, _pendingBuffer!, _pendingOffset, bytes.Length);
            }

            waiting.TrySetResult(bytes.Length);
        }

        public void Unplug() => Fail(new IOException("The device does not recognize the command."));

        public void Release()
        {
            Released = true;
            Fail(new ObjectDisposedException("SafeFileHandle"));
        }

        public override Task<int> ReadAsync(byte[] buffer, int offset, int count, CancellationToken cancellationToken)
        {
            lock (_gate)
            {
                if (_failure != null) return Task.FromException<int>(_failure);
                if (_incoming.Count > 0)
                {
                    byte[] next = _incoming.Dequeue();
                    Array.Copy(next, 0, buffer, offset, next.Length);
                    return Task.FromResult(next.Length);
                }

                // Like the real serial stream on Windows, the pending read ignores the token: only
                // data, a failure or the handle going away ends it.
                _pending = new TaskCompletionSource<int>(TaskCreationOptions.RunContinuationsAsynchronously);
                _pendingBuffer = buffer;
                _pendingOffset = offset;
                return _pending.Task;
            }
        }

        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default)
        {
            if (FailWrites || _failure != null) throw new IOException("The device does not recognize the command.");
            Written += System.Text.Encoding.ASCII.GetString(buffer.Span);
            return ValueTask.CompletedTask;
        }

        public override Task FlushAsync(CancellationToken cancellationToken) => Task.CompletedTask;

        public override void Flush()
        {
        }

        public override int Read(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();

        public override void SetLength(long value) => throw new NotSupportedException();

        public override void Write(byte[] buffer, int offset, int count) => throw new NotSupportedException();

        private void Fail(Exception failure)
        {
            TaskCompletionSource<int>? waiting;
            lock (_gate)
            {
                _failure ??= failure;
                waiting = _pending;
                _pending = null;
            }

            waiting?.TrySetException(failure);
        }
    }
}
