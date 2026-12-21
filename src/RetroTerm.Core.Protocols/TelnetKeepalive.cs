//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

namespace RetroTerm.Core.Protocols;

/// <summary>
/// The telnet keepalive: IAC NOP (RFC 854, the "No operation" command, bytes 255 241) sent every
/// so many seconds while a Telnet or TN3270 connection is open. It keeps an idle session alive
/// behind a firewall or NAT box that drops quiet connections, and a write on a dead line fails
/// early instead of when the user next presses a key (docs\VISTA-TN3270-ANALYSIS.md section 2.6;
/// Vista TN3270 sends one every 240 seconds by default).
/// </summary>
/// <remarks>
/// <para>
/// The one place the keepalive is timed, for TelnetConnection and Tn3270Connection alike. The
/// connection owns the writing: it hands in a callback that writes the two bytes through its own
/// single write path, so a NOP never lands in the middle of a data block, with or without TLS.
/// </para>
/// <para>
/// Off by default (0 seconds). A test drives <see cref="TickAsync"/> directly instead of waiting
/// for the timer.
/// </para>
/// </remarks>
public sealed class TelnetKeepalive : IDisposable
{
    /// <summary>
    /// The setting that means no keepalive. A connection with no stored keepalive gets
    /// DefaultSeconds, which is also Off.
    /// </summary>
    public const int Off = 0;

    /// <summary>
    /// The keepalive a connection gets when none is chosen: OFF. Ronny decided on 21 December 2026
    /// that the keepalive is an option that is off by default, because the telnet on an ND
    /// machine (SINTRAN) does not like the NOPs. This replaces his decision of 30 November 2026,
    /// which had it on at 240 seconds (the default in IBM Vista TN3270 V1.30). Holds for new
    /// connections and for saved ones that never stored a keepalive; 10 to 3600 seconds can still
    /// be chosen per connection. Quick Connect sets Off itself, whatever this is.
    /// </summary>
    public const int DefaultSeconds = Off;

    /// <summary>
    /// The shortest interval accepted, in seconds.
    /// </summary>
    public const int MinSeconds = 10;

    /// <summary>
    /// The longest interval accepted, in seconds (one hour).
    /// </summary>
    public const int MaxSeconds = 3600;

    /// <summary>
    /// Telnet IAC (interpret as command), RFC 854.
    /// </summary>
    public const byte Iac = 255;

    /// <summary>
    /// Telnet NOP (no operation), RFC 854.
    /// </summary>
    public const byte Nop = 241;

    private readonly Func<byte[], Task> _write;
    private readonly Action<Exception> _failed;
    private readonly object _timerLock = new object();
    private Timer? _timer;

    /// <summary>
    /// Says a NOP was written to the host.
    /// </summary>
    /// <param name="bytes">
    /// The bytes written: IAC NOP.
    /// </param>
    public delegate void NopWrittenHandler(byte[] bytes);

    /// <summary>
    /// Raised after each NOP is written, on the timer thread. The session uses it to put the NOP
    /// in the protocol trace: the NOP goes out through the connection's own write path, under the
    /// session, so without this the trace showed what a host answered to it with nothing sent
    /// before (4 December 2026, a RetroCore terminal port echoing each NOP as "??").
    /// </summary>
    public event NopWrittenHandler? NopWritten;

    /// <summary>
    /// Creates a keepalive that is not running yet.
    /// </summary>
    /// <param name="seconds">
    /// The interval in seconds; 0 for none. Anything else outside 10 to 3600 is refused.
    /// </param>
    /// <param name="write">
    /// Writes the bytes it is given through the connection's single write path.
    /// </param>
    /// <param name="failed">
    /// Told when a NOP could not be written; the connection logs it and raises its error event.
    /// </param>
    public TelnetKeepalive(int seconds, Func<byte[], Task> write, Action<Exception> failed)
    {
        string? bad = CheckSeconds(seconds);
        if (bad != null)
        {
            throw new ArgumentOutOfRangeException(nameof(seconds), bad);
        }

        Seconds = seconds;
        _write = write ?? throw new ArgumentNullException(nameof(write));
        _failed = failed ?? throw new ArgumentNullException(nameof(failed));
    }

    /// <summary>
    /// Gets the interval in seconds; 0 when the keepalive is off.
    /// </summary>
    public int Seconds { get; }

    /// <summary>
    /// Gets a value indicating whether the timer is running.
    /// </summary>
    public bool IsRunning
    {
        get
        {
            lock (_timerLock)
            {
                return _timer != null;
            }
        }
    }

    /// <summary>
    /// Gets how many NOPs have been written since this keepalive was made.
    /// </summary>
    public int NopsSent { get; private set; }

    /// <summary>
    /// Checks an interval, and says in plain words what is wrong with it.
    /// </summary>
    /// <param name="seconds">
    /// The interval in seconds.
    /// </param>
    /// <returns>
    /// Null when it is 0 (off) or from 10 to 3600; otherwise the reason it is refused.
    /// </returns>
    public static string? CheckSeconds(int seconds)
    {
        if (seconds == Off || (seconds >= MinSeconds && seconds <= MaxSeconds))
        {
            return null;
        }

        return "keepalive must be 0 (off) or from " + MinSeconds.ToString(CultureInfo.InvariantCulture)
            + " to " + MaxSeconds.ToString(CultureInfo.InvariantCulture) + " seconds, not "
            + seconds.ToString(CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Starts the timer, when the keepalive is on. Called when the connection is up.
    /// </summary>
    public void Start()
    {
        if (Seconds == Off)
        {
            return;
        }

        lock (_timerLock)
        {
            _timer?.Dispose();
            TimeSpan period = TimeSpan.FromSeconds(Seconds);
            _timer = new Timer(OnTimer, null, period, period);
        }
    }

    /// <summary>
    /// Stops the timer. Called when the connection goes down for any reason; safe to call twice.
    /// </summary>
    public void Stop()
    {
        lock (_timerLock)
        {
            _timer?.Dispose();
            _timer = null;
        }
    }

    /// <summary>
    /// What the timer does: writes IAC NOP, when the timer is running. A test calls it directly.
    /// </summary>
    /// <returns>
    /// A task that completes when the NOP is written, or at once when the keepalive is stopped.
    /// </returns>
    public async Task TickAsync()
    {
        if (!IsRunning)
        {
            return;
        }

        try
        {
            byte[] nop = new byte[] { Iac, Nop };
            await _write(nop).ConfigureAwait(false);
            NopsSent++;
            NopWritten?.Invoke(nop);
        }
        catch (Exception ex)
        {
            // A write that fails here means the line is gone: finding that early is what the
            // keepalive is for. The timer thread has nobody to throw to, so the connection is
            // told, and it logs the failure and raises it as a connection error.
            Stop();
            _failed(ex);
        }
    }

    /// <summary>
    /// Stops the timer.
    /// </summary>
    public void Dispose() => Stop();

    private void OnTimer(object? state) => _ = TickAsync();
}
