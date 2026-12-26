//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Opcom;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Core.Transfer;

namespace RetroTerm.Core.Session;

/// <summary>
/// Represents a terminal session that coordinates between a connection and an emulator.
/// This is the business logic layer that sits between the UI and the protocol/emulation layers.
/// </summary>
public partial class TerminalSession : IDisposable
{
    private IConnection? _connection;
    private readonly SessionPump _pump;

    /// <summary>
    /// Timer that runs the emulator's own clock (<see cref="IPeriodicTickSource"/>), or null when
    /// the current emulator has none.
    /// </summary>
    private System.Threading.Timer? _periodicTimer;

    /// <summary>
    /// 1 while a tick is queued on the session thread and has not run yet, so a busy session
    /// does not pile up ticks.
    /// </summary>
    private int _periodicTickQueued;
    private ISessionDataLogger? _dataLogger;

    // Traffic counters for diagnosis ("time since last byte" tells busy from broken —
    // see docs\MCP-AND-SCRIPTING.md, "Rules the design enforces"). Interlocked because receive counting
    // happens on the network thread while status readers are on UI/MCP threads.
    private long _bytesReceived;
    private long _bytesSent;
    private long _lastReceiveStopwatchTicks; // Stopwatch.GetTimestamp() at last receive; 0 = never
    private IFileTransferHandler? _transferHandler;
    private volatile bool _isTransferActive;
    private IOpcomHandler? _opcomHandler;
    private bool _disposed;

    /// <summary>
    /// Gets the current connection, or null if not connected
    /// </summary>
    public IConnection? Connection => _connection;

    /// <summary>
    /// Gets the terminal emulator for this session.
    /// </summary>
    /// <remarks>
    /// Replaceable while connected - see <see cref="ChangeEmulatorAsync"/>. Anything holding on to
    /// this reference across that call is holding the OLD terminal, so subscribe to
    /// <see cref="EmulatorChanged"/> rather than caching it.
    /// </remarks>
    public TerminalEmulatorBase Emulator { get; private set; }

    /// <summary>
    /// Gets or sets where this session's prints go, per output word (pdf, printer, text). Set by
    /// the window from the connection's printer settings; null leaves only text, in the default
    /// printer folder. Read on the session thread; a reference assignment needs no lock.
    /// </summary>
    public Terminal.Printing.PrintOutputChooser? PrintOutputs { get; set; }

    /// <summary>
    /// Gets whether the session is currently connected
    /// </summary>
    public bool IsConnected => _connection?.IsConnected ?? false;

    /// <summary>
    /// Gets whether a file transfer is currently active: a Kermit, XMODEM or ZMODEM transfer
    /// through a transfer handler, or an IND$FILE transfer on a 3270 tab.
    /// </summary>
    /// <remarks>
    /// The IND$FILE one counts since 28 November 2026, so the main window's XFR indicator and
    /// transfer menu show it the same way as the others.
    /// </remarks>
    public bool IsTransferActive => _isTransferActive || _hostFileTransferRunning != 0;

    /// <summary>
    /// What a script, MCP or the keyboard is told when it tries to type into a tab whose
    /// IND$FILE transfer is running.
    /// </summary>
    public const string HostFileTransferRunningMessage = "A file transfer is running on this tab. Nothing can be typed into it until the transfer ends.";

    // 1 while an IND$FILE transfer owns this tab (BeginHostFileTransfer to EndHostFileTransfer),
    // and the bytes it has moved so far. Interlocked: set on the session thread, read anywhere.
    private int _hostFileTransferRunning;
    private long _hostFileTransferBytes;

    /// <summary>
    /// Gets whether an IND$FILE transfer owns this tab now: from the moment its command is typed
    /// until the host's closing message (or the connection's end).
    /// </summary>
    /// <remarks>
    /// While it does, commands that type into the tab are refused
    /// (ISessionCommand.TypesIntoTheTab, checked by CommandRegistry), and so are
    /// <see cref="SendInputAsync"/> and <see cref="SendBytesAsync"/>, with
    /// <see cref="HostFileTransferRunningMessage"/>.
    /// </remarks>
    public bool IsHostFileTransferRunning => Volatile.Read(ref _hostFileTransferRunning) != 0;

    /// <summary>
    /// How a host file transfer waits out its timeout: given the milliseconds and the
    /// cancellation token, a task that completes when the time is up. Task.Delay on the wall
    /// clock unless a test hands in one it ends by hand, so a timeout test never races the
    /// wall clock. (RetroTerm.Core targets netstandard2.1, which has no TimeProvider.)
    /// </summary>
    public Func<int, CancellationToken, Task> TransferTimeout { get; set; } = Task.Delay;

    /// <summary>
    /// Gets the file bytes the running (or last) IND$FILE transfer has moved.
    /// </summary>
    public long HostFileTransferBytes => Interlocked.Read(ref _hostFileTransferBytes);

    /// <summary>
    /// Raised each time the running IND$FILE transfer moves a data record; the argument is the
    /// file bytes moved so far. Raised on the session thread.
    /// </summary>
    public event Action<long>? HostFileTransferProgress;

    /// <summary>
    /// Marks the tab as owned by an IND$FILE transfer. HostFileTransfer.RunAsync calls it just
    /// before the command is typed.
    /// </summary>
    /// <returns>
    /// False when a transfer of any kind is already running; nothing is changed then.
    /// </returns>
    public bool BeginHostFileTransfer()
    {
        if (_isTransferActive || Interlocked.CompareExchange(ref _hostFileTransferRunning, 1, 0) != 0)
        {
            return false;
        }

        Interlocked.Exchange(ref _hostFileTransferBytes, 0);
        TransferStateChanged?.Invoke(true);
        return true;
    }

    /// <summary>
    /// Records the IND$FILE transfer's progress and raises <see cref="HostFileTransferProgress"/>.
    /// </summary>
    /// <param name="bytes">
    /// The file bytes moved so far.
    /// </param>
    public void ReportHostFileTransferProgress(long bytes)
    {
        Interlocked.Exchange(ref _hostFileTransferBytes, bytes);
        HostFileTransferProgress?.Invoke(bytes);
    }

    /// <summary>
    /// The IND$FILE transfer has ended: the tab takes input again. Does nothing when none was
    /// running.
    /// </summary>
    public void EndHostFileTransfer()
    {
        if (Interlocked.Exchange(ref _hostFileTransferRunning, 0) != 0)
        {
            TransferStateChanged?.Invoke(false);
        }
    }

    /// <summary>
    /// Gets the active file transfer handler, or null if no transfer is in progress.
    /// </summary>
    public IFileTransferHandler? ActiveTransferHandler => _transferHandler;

    /// <summary>
    /// Gets the active OPCOM handler, or null if OPCOM mode is not active.
    /// </summary>
    public IOpcomHandler? ActiveOpcomHandler => _opcomHandler;

    /// <summary>
    /// Gets whether OPCOM mode is currently active.
    /// </summary>
    public bool IsOpcomActive => _opcomHandler?.IsActive ?? false;

    /// <summary>
    /// Gets the current connection status
    /// </summary>
    public ConnectionStatus Status => _connection?.Status ?? ConnectionStatus.Disconnected;

    /// <summary>
    /// Gets or sets the session data logger for recording raw bytes on the wire
    /// </summary>
    public ISessionDataLogger? DataLogger
    {
        get => Volatile.Read(ref _dataLogger);
        set => Volatile.Write(ref _dataLogger, value);
    }

    /// <summary>
    /// Total bytes received from the host over this session's lifetime (across reconnects).
    /// </summary>
    public long BytesReceived => Interlocked.Read(ref _bytesReceived);

    /// <summary>
    /// Total bytes sent to the host over this session's lifetime (across reconnects).
    /// </summary>
    public long BytesSent => Interlocked.Read(ref _bytesSent);

    /// <summary>
    /// Time since the last byte arrived from the host, or null if nothing was ever
    /// received. The single most useful diagnostic for "is the machine busy or broken".
    /// </summary>
    public TimeSpan? TimeSinceLastReceive
    {
        get
        {
            long last = Interlocked.Read(ref _lastReceiveStopwatchTicks);
            if (last == 0)
            {
                return null;
            }
            long delta = System.Diagnostics.Stopwatch.GetTimestamp() - last;
            return TimeSpan.FromSeconds((double)delta / System.Diagnostics.Stopwatch.Frequency);
        }
    }

    /// <summary>
    /// Event raised when the connection status changes
    /// </summary>
    public event Action<ConnectionStatus>? StatusChanged;

    /// <summary>
    /// Raw bytes received from the host, raised on the SESSION PUMP thread after data
    /// logging but before any routing (OPCOM/transfer/emulator). This is the seam the
    /// MCP layer uses to forward host output to a client. The array is a copy owned by
    /// the subscriber. Only fires (and only allocates) when someone is subscribed.
    /// Handlers must return quickly — they run in line with emulation.
    /// </summary>
    public event Action<byte[]>? DataReceived;

    /// <summary>
    /// Event raised when a connection error occurs
    /// </summary>
    public event Action<Exception>? ErrorOccurred;

    /// <summary>
    /// Raised when the connection drops WITHOUT a user-initiated disconnect (remote
    /// close, network failure). User-initiated DisconnectAsync never fires this —
    /// it unsubscribes from the connection first, same as StatusChanged.
    /// This is the seam the script runner and MCP layer subscribe to: stop the
    /// running script, tell the client, update status — no modal dialogs anywhere.
    /// </summary>
    public event Action<string>? ConnectionLost;

    /// <summary>
    /// Event raised when the terminal display needs to be updated
    /// </summary>
    public event Action? DisplayInvalidated;

    /// <summary>
    /// Event raised when a file transfer starts or stops (true=active, false=inactive)
    /// </summary>
    public event Action<bool>? TransferStateChanged;

    /// <summary>
    /// Event raised when file transfer progress updates
    /// </summary>
    public event Action<TransferProgress>? TransferProgressChanged;

    /// <summary>
    /// Gets or sets whether Kermit auto-detect receive is enabled.
    /// When enabled, incoming data is scanned for Kermit Send-Init packets.
    /// </summary>
    public bool KermitAutoDetectEnabled { get; set; }

    /// <summary>
    /// Event raised when a Kermit Send-Init packet is detected in the incoming data stream.
    /// The UI should prompt the user for a save directory and start a receive operation.
    /// </summary>
    public event Action? KermitSendInitDetected;

    /// <summary>
    /// Gets or sets the session title (for display in UI)
    /// </summary>
    public string Title { get; set; }

    /// <summary>
    /// This session's feed into the protocol trace (the Protocol Monitor, TRACEREAD).
    /// </summary>
    public ProtocolTraceChannel ProtocolTrace { get; }

    /// <summary>
    /// Gets or sets the host of the card reader SUBMIT sends a job to, from the connection's
    /// settings (HostConfiguration.CardReaderHost, or the connection's own host when that is
    /// empty). Null when the connection has no card reader.
    /// </summary>
    public string? CardReaderHost { get; set; }

    /// <summary>
    /// Gets or sets the TCP port of the card reader SUBMIT sends a job to, from the connection's
    /// settings (HostConfiguration.CardReaderPort). Null when the connection has none; SUBMIT
    /// then refuses.
    /// </summary>
    public int? CardReaderPort { get; set; }

    /// <summary>
    /// The connection's auto resize setting: true when the window decides the columns and rows
    /// (and the host is told each new size), false when the size stays the connection's setting,
    /// null when the connection says nothing and the terminal's own default applies.
    /// </summary>
    /// <remarks>
    /// Kept on the session, not on the window's control, so every way a connection is made sets
    /// it in one place: the window's own connect paths (through TabSession) and the CONNECT
    /// command, which runs from a script or over MCP and never sees the window. Until 28 November
    /// 2026 it lived only on the control, so a CONNECT by stored name kept whatever the tab had.
    /// Whether the terminal may follow the window at all is decided by
    /// TerminalSizeChoices.FollowsWindow, which ignores this for a terminal with a fixed screen.
    /// </remarks>
    public bool? AutoResize
    {
        get => _autoResize;
        set
        {
            if (_autoResize == value) return;
            _autoResize = value;
            AutoResizeChanged?.Invoke();
        }
    }

    private bool? _autoResize;

    /// <summary>
    /// Raised when <see cref="AutoResize"/> changes, on the thread that changed it. The window
    /// moves the new value onto its control from here.
    /// </summary>
    public event Action? AutoResizeChanged;

    /// <summary>
    /// Raised by CONNECT after it has connected this session, with the settings it connected with,
    /// on the thread CONNECT ran on.
    /// </summary>
    /// <remarks>
    /// A desktop tab takes them as its own connection (TabSession.LastConnectionParameters), which
    /// is where everything a connection decides about its tab is applied: the printer settings, the
    /// Delete key, what Enter reconnects to. Until 26 December 2026 CONNECT from a script or MCP
    /// never told the tab, so a stored printer connection's 3287 settings did not reach a tab that
    /// was already open (PLAN.md, Q5c).
    /// </remarks>
    public event Action<ConnectionFactory.ConnectionParameters>? ConnectedWithSettings;

    /// <summary>
    /// Tells whoever owns this session the settings it was just connected with. CONNECT calls it.
    /// </summary>
    /// <param name="parameters">
    /// The settings the connection was made with.
    /// </param>
    public void ReportConnectedWith(ConnectionFactory.ConnectionParameters parameters)
    {
        if (parameters == null) throw new ArgumentNullException(nameof(parameters));
        ConnectedWithSettings?.Invoke(parameters);
    }

    /// <summary>
    /// Creates a new terminal session with the specified emulator
    /// </summary>
    public TerminalSession(TerminalEmulatorBase emulator, string title = "Terminal")
    {
        Emulator = emulator ?? throw new ArgumentNullException(nameof(emulator));
        Title = title;

        // This session's own protocol trace feed: its own decoders, made by whichever emulator
        // is current, and its title on every entry (ProtocolTraceChannel remarks).
        ProtocolTrace = new ProtocolTraceChannel(() => Title, () => Emulator);

        // THE THREADING RULE: the network thread produces, this pump's task is the only
        // code that mutates the emulator/buffer, UI and MCP consume events/snapshots.
        // See SessionPump for the full contract.
        _pump = new SessionPump(ProcessReceivedData, ex => ErrorOccurred?.Invoke(ex));

        // Hardware with a clock of its own (the TD720 board's NMI) ticks on the session thread.
        UpdatePeriodicTick();

        // Wire up emulator events
        Emulator.Invalidated += OnEmulatorInvalidated;

        // Wire up TDV-specific query/response events
        // NOTE: This is called before connection, but the event handler checks _connection when it fires
        WireTDVQueryResponse();

        // Wire the generic (non-TDV) terminal-to-host channel. Every emulator has this;
        // TDV additionally has its own string channel above. Without this subscription a
        // VT100 session generated DA/DSR/CPR replies and silently dropped them.
        WireEmulatorResponse();

        // Route "I need a fresh frame" requests from the UI onto the pump. Capturing a frame reads
        // the live buffer, so it may only happen on the single writer thread — that is the whole
        // point of the frame handoff. Without this the UI would have to touch the buffer itself.
        WireFrameRequests();
    }

    /// <summary>
    /// Makes the emulator's frame requests run on the session pump. Safe to call again after the
    /// emulator changes — the handler is removed before it is re-added.
    /// </summary>
    public void WireFrameRequests()
    {
        Emulator.FrameRequested -= OnFrameRequested;
        Emulator.FrameRequested += OnFrameRequested;
    }

    /// <summary>
    /// Captures a frame on the pump thread. Fire-and-forget: the UI asked for a repaint, and the
    /// frame it gets is whichever one the pump produces next.
    /// </summary>
    private void OnFrameRequested()
    {
        _ = _pump.RunAsync(() => Emulator.PublishFrame());
    }

    /// <summary>
    /// Starts the tick timer when the current emulator has a clock of its own, and stops it when
    /// it has none. Called when the session is made and when the emulator is replaced.
    /// </summary>
    private void UpdatePeriodicTick()
    {
        _periodicTimer?.Dispose();
        _periodicTimer = null;

        if (Emulator is IPeriodicTickSource source)
        {
            int interval = source.TickIntervalMilliseconds;
            _periodicTimer = new System.Threading.Timer(OnPeriodicTimer, null, interval, interval);
        }
    }

    /// <summary>
    /// Timer thread: queues one tick on the session thread unless one is still waiting there.
    /// </summary>
    private void OnPeriodicTimer(object? state)
    {
        if (_disposed || Interlocked.Exchange(ref _periodicTickQueued, 1) == 1) return;

        _ = _pump.RunAsync(RunPeriodicTick);
    }

    /// <summary>
    /// Session thread: runs one tick of the current emulator's clock and publishes a frame when
    /// the screen changed.
    /// </summary>
    internal void RunPeriodicTick()
    {
        Volatile.Write(ref _periodicTickQueued, 0);
        if (Emulator is IPeriodicTickSource source && source.OnPeriodicTick())
        {
            Emulator.PublishFrame();
        }
    }

    /// <summary>
    /// Writes a job the host printed through the terminal's printer port. Runs on the session
    /// thread. A print that cannot be made (no window to print in, a folder that cannot be
    /// written) is reported through <see cref="ErrorOccurred"/>, never dropped in silence.
    /// </summary>
    /// <param name="job">
    /// The finished job.
    /// </param>
    private void OnHostPrintJob(Terminal.Printing.PrintJob job)
    {
        try
        {
            Terminal.Printing.ScreenPrinter.PrintHostJob(this, job, DateTime.Now);
        }
        catch (Exception ex) when (ex is InvalidOperationException || ex is System.IO.IOException || ex is UnauthorizedAccessException)
        {
            ErrorOccurred?.Invoke(ex);
        }
    }

    /// <summary>
    /// Wires the emulator's generic byte-oriented reply channel
    /// (<see cref="TerminalEmulatorBase.DataToSend"/>) to the connection. Safe to call
    /// again after the emulator changes — the handler is removed before it is re-added.
    /// </summary>
    public void WireEmulatorResponse()
    {
        Emulator.DataToSend -= OnEmulatorDataToSend;
        Emulator.DataToSend += OnEmulatorDataToSend;

        // A terminal whose host can ask for a print (the 3270's Start Print) prints through the
        // one shared path, to a PDF, as a print a person sees happen on their tab.
        if (Emulator is Terminal.Printing.ILocalCopyTerminal localCopy)
        {
            localCopy.LocalCopyPrinter = () => Terminal.Printing.ScreenPrinter.Print(this, Terminal.Printing.ScreenPrinter.HostPrintOutput, true, DateTime.Now);
        }

        // A VT or TDV host prints through the terminal's printer port (media copy: screen print,
        // printer controller or relay mode, autoprint). The port gathers each print into a job
        // and it goes out through the same shared path, to a PDF named after the connection. A
        // sink someone already attached (a test, a caller with its own printer) is kept.
        if (Emulator.PrintSink == null)
        {
            Emulator.PrintSink = new Terminal.Printing.HostPrintCollector(OnHostPrintJob);
        }

        // A block-mode emulator (the IBM 3270) changes its own screen on key presses, which arrive
        // on the UI thread. Hand it the pump, the only thread allowed to change an emulator.
        if (Emulator is Terminal.Input.ILocalKeyboard localKeyboard)
        {
            localKeyboard.SessionThread = job => _ = _pump.RunAsync(() => job());
        }

        // A key that sends a break rather than data (the 3270 Attn key).
        if (Emulator is IBreakSource breakSource)
        {
            breakSource.BreakRequested -= OnEmulatorBreakRequested;
            breakSource.BreakRequested += OnEmulatorBreakRequested;
        }

        // Keys a TN3270E connection sends as telnet commands (the 3270 Sys Req and Attn).
        if (Emulator is ITn3270EAware tn3270eKeys)
        {
            tn3270eKeys.Tn3270EKeyPressed -= OnEmulatorTn3270EKeyPressed;
            tn3270eKeys.Tn3270EKeyPressed += OnEmulatorTn3270EKeyPressed;
        }

        // An emulator that shows the connection on its screen (the 3270's line 25) starts from
        // the state the connection is in now.
        TellEmulatorConnectionStatus(Status);
    }

    /// <summary>
    /// Sends the break an emulator asked for, when the connection can send one.
    /// </summary>
    /// <remarks>
    /// Raised on the pump thread after the key's data went to the connection, so the order on
    /// the wire is the data, then the break (x3270, Attn_action: PA1, then TELNET BREAK).
    /// </remarks>
    private void OnEmulatorBreakRequested()
    {
        if (_connection is IBreakConnection breakConnection && _connection.IsConnected)
        {
            ApplicationLogger.Log(LogCategory.Session, LogLevel.Debug, "TerminalSession", "Break sent");
            breakConnection.SendBreak();
            return;
        }

        ApplicationLogger.Log(LogCategory.Session, LogLevel.Warn, "TerminalSession",
            $"Break asked for but the connection cannot send one (status: {_connection?.Status})");
    }

    /// <summary>
    /// Hands a connection state change to an emulator that shows it, on the pump thread.
    /// </summary>
    private void TellEmulatorConnectionStatus(ConnectionStatus status)
    {
        if (Emulator is IConnectionStatusAware aware)
        {
            _ = _pump.RunAsync(() => aware.ConnectionStatusChanged(status));
        }
    }

    /// <summary>
    /// Hands the host's end-of-print-job signal to a printer emulator, on the pump thread, after
    /// every record that arrived before it. Raised by the connection on its own thread.
    /// </summary>
    private void OnConnectionEndOfJobReceived()
    {
        if (Emulator is IPrintJobEndAware aware)
        {
            _ = _pump.RunAsync(aware.EndOfJobReceived);
        }
    }

    /// <summary>
    /// Hands the connection's TN3270E state to an emulator whose keys depend on it, on the pump
    /// thread. Raised by the connection on its own thread.
    /// </summary>
    /// <param name="on">
    /// True when TN3270E is in force.
    /// </param>
    private void OnConnectionTn3270EChanged(bool on)
    {
        if (Emulator is ITn3270EAware aware)
        {
            ITn3270EConnection? tn3270e = on ? _connection as ITn3270EConnection : null;
            string? luName = tn3270e?.GrantedLuName;
            bool bindImage = tn3270e != null && tn3270e.BindImageAgreed;
            bool sysReq = tn3270e != null && tn3270e.SysReqAgreed;
            bool responses = tn3270e != null && tn3270e.ResponsesAgreed;
            _ = _pump.RunAsync(() => aware.Tn3270EChanged(on, luName, bindImage, sysReq, responses));
        }
    }

    /// <summary>
    /// Hands a TN3270E message that is not 3270 data (BIND image, UNBIND, SSCP-LU or NVT text)
    /// to the emulator, on the pump thread, after every record that arrived before it. Raised
    /// by the connection on its own thread.
    /// </summary>
    /// <param name="kind">
    /// What the message is.
    /// </param>
    /// <param name="data">
    /// Its data part; the connection's copy, valid after the call.
    /// </param>
    private void OnConnectionTn3270EHostMessage(Tn3270EHostMessage kind, ReadOnlyMemory<byte> data)
    {
        // SCS-DATA is printer data that the host may want answered, exactly like a 3270 record
        // (RFC 2355 section 10.4.1), so the connection is told when it starts and how it went, in
        // the same order as the records (the connection keeps one queue for both).
        if (kind == Tn3270EHostMessage.ScsData && _connection is IHostRecordResponseConnection responder)
        {
            _ = _pump.RunAsync(() => ProcessScsRecord(responder, data.Span));
            return;
        }

        if (Emulator is ITn3270EAware aware)
        {
            _ = _pump.RunAsync(() => aware.Tn3270EHostMessageReceived(kind, data.Span));
            return;
        }

        ApplicationLogger.Log(LogCategory.Session, LogLevel.Warn, "TerminalSession",
            $"TN3270E {kind} message dropped: the emulator does not take TN3270E messages");
    }

    /// <summary>
    /// Sends a key the emulator asked to go as a telnet command (Sys Req, Attn under TN3270E).
    /// Raised on the pump thread after any data the same key sent.
    /// </summary>
    /// <param name="key">
    /// Which key.
    /// </param>
    private void OnEmulatorTn3270EKeyPressed(Tn3270EKey key)
    {
        if (_connection is ITn3270EConnection tn3270e && _connection.IsConnected)
        {
            if (key == Tn3270EKey.SysReq)
            {
                tn3270e.SendSysReq();
            }
            else if (key == Tn3270EKey.ErrorConditionCleared)
            {
                tn3270e.SendErrorConditionCleared();
            }
            else
            {
                tn3270e.SendAttention();
            }

            return;
        }

        ApplicationLogger.Log(LogCategory.Session, LogLevel.Warn, "TerminalSession",
            $"TN3270E key {key} asked for but the connection cannot send it (status: {_connection?.Status})");
    }

    /// <summary>
    /// Sends an emulator-generated reply (DA, DSR, CPR, ...) back to the host.
    /// This is now the ONLY path from an emulator to the host. It takes bytes, so nothing is lost
    /// to text encoding — a reply may legitimately contain bytes above 0x7F, and the TDV path that
    /// used to encode replies as UTF-8 would have turned any such byte into two on the wire.
    /// </summary>
    private async void OnEmulatorDataToSend(byte[] data)
    {
        if (data == null || data.Length == 0)
        {
            return;
        }

        if (_connection?.IsConnected != true)
        {
            ApplicationLogger.Log(LogCategory.Session, LogLevel.Warn, "TerminalSession",
                $"Emulator reply ready but connection is not connected (status: {_connection?.Status})");
            return;
        }

        try
        {
            // The loggers get a copy without what was typed into hidden fields (a 3270 password,
            // IHiddenInputRedaction); only the connection gets the real bytes. Made only when
            // something is logging, and here on the raising thread (the pump), before the await,
            // while the emulator's screen is still the one the record came from.
            ISessionDataLogger? dataLogger = Volatile.Read(ref _dataLogger);
            bool debugLog = ApplicationLogger.IsEnabled(LogCategory.Session, LogLevel.Debug);
            byte[] forLogs = data;
            if ((dataLogger != null || ProtocolTracer.Enabled || debugLog) && Emulator is IHiddenInputRedaction redaction)
            {
                forLogs = redaction.RedactHiddenInput(data);
            }

            dataLogger?.LogOutgoing(forLogs);

            // THE single TX feed point for the protocol trace (emulator reply path).
            ProtocolTrace.TraceOutgoing(forLogs);

            if (debugLog)
            {
                ApplicationLogger.Log(LogCategory.Session, LogLevel.Debug, "TerminalSession",
                    $"Emulator reply, {data.Length} bytes", forLogs);
            }

            Interlocked.Add(ref _bytesSent, data.Length);

            await _connection.SendAsync(data).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ApplicationLogger.Log(LogCategory.Session, LogLevel.Error, "TerminalSession",
                $"Failed to send emulator reply: {ex}");
        }
    }

    /// <summary>
    /// Wires up TDV query/response handling.
    ///
    /// There is no longer a separate TDV send path: TDV replies travel down the same byte channel
    /// as every other emulator's, so this delegates to <see cref="WireEmulatorResponse"/>. It is
    /// kept because callers ask for it by name, and because "have TDV replies been wired up?" is
    /// still a reasonable question to ask a session.
    ///
    /// The old arrangement had the session subscribe to TDVEmulatorBase.OnResponseReady and encode
    /// the string as UTF-8. Two send paths meant two near-identical handlers to keep in step, and
    /// UTF-8 would have mangled any reply byte above 0x7F. OnResponseReady still fires — it is an
    /// observation point now, not a wire.
    /// </summary>
    public void WireTDVQueryResponse()
    {
        WireEmulatorResponse();

        ApplicationLogger.Log(LogCategory.Session, LogLevel.Debug, "TerminalSession",
            $"Query/response wired for {Emulator.GetType().Name} (unified byte channel)");
    }

    // A keepalive NOP was written: record it in the trace (timer thread; the channel locks itself).
    private void OnKeepaliveNopWritten(byte[] bytes) => ProtocolTrace.TraceKeepaliveNop(bytes);

    /// <summary>
    /// Connects the session using the specified connection
    /// </summary>
    public async Task ConnectAsync(IConnection connection, CancellationToken cancellationToken = default)
    {
        if (_connection != null)
        {
            throw new InvalidOperationException("Session is already connected. Disconnect first.");
        }

        if (connection == null)
        {
            throw new ArgumentNullException(nameof(connection));
        }

        // A new connection: every automatic reply is armed again, once-per-connection ones too.
        AutoReplies.ResetForNewConnection();

        // Store connection and wire up events
        _connection = connection;
        _connection.StatusChanged += OnConnectionStatusChanged;
        _connection.DataReceived += OnConnectionDataReceived;
        _connection.ErrorOccurred += OnConnectionError;
        if (_connection is ITn3270EConnection tn3270e)
        {
            tn3270e.Tn3270EChanged += OnConnectionTn3270EChanged;
            tn3270e.HostMessageReceived += OnConnectionTn3270EHostMessage;
            OnConnectionTn3270EChanged(tn3270e.InTn3270E);
        }

        if (_connection is IPrintJobEndConnection printJobEnd)
        {
            printJobEnd.EndOfJobReceived += OnConnectionEndOfJobReceived;
        }

        // Keepalive NOPs go out under the session; this puts each one in the protocol trace.
        if (_connection is IKeepaliveConnection keepalive)
        {
            keepalive.Keepalive.NopWritten += OnKeepaliveNopWritten;
        }

        try
        {
            // Tell the connection how big the screen is BEFORE it opens, so the size the host is
            // given at login is the emulator's. Until 27 September 2026 nothing did this: a Telnet
            // connection answered DO NAWS with its own 80 by 24 default and an SSH pty was opened
            // at 80 by 24, whatever the emulator was, until a window resize or an EMULATION change
            // happened to send the real value. Before ConnectAsync nothing goes on the wire - the
            // Telnet and SSH connections only record the value - and a transport with no notion
            // of size (serial, gateway) ignores it.
            await _connection.ResizeTerminalAsync(Emulator.Width, Emulator.Height, cancellationToken);

            // Attempt to connect
            await _connection.ConnectAsync(cancellationToken);

            // Update title with connection info
            Title = $"Terminal - {_connection.Description}";

            // CRITICAL: Re-wire query/response after connection is established
            // This ensures the event handlers have access to _connection
            WireTDVQueryResponse();
            WireEmulatorResponse();
            WireFrameRequests();
        }
        catch
        {
            // Clean up on connection failure
            CleanupConnection();
            throw;
        }
    }

    /// <summary>
    /// Raised after the session's emulator has been replaced, carrying the new one.
    /// </summary>
    /// <remarks>
    /// The UI rewires its canvas from here rather than the caller doing it, so every way of changing
    /// the terminal - the menu, a script, an MCP call - ends up wired the same. That is the
    /// two-surface rule this repository already has: put the behaviour where it cannot be skipped.
    /// </remarks>
    public event Action<TerminalEmulatorBase>? EmulatorChanged;

    /// <summary>
    /// Swaps in a different terminal emulator without disturbing the connection.
    /// </summary>
    /// <remarks>
    /// <para><b>The connection is untouched on purpose</b></para>
    /// Picking the wrong terminal type is usually discovered AFTER logging in, and dropping the line
    /// to correct it means logging in again. Nothing about the socket depends on which terminal is
    /// decoding the bytes, so nothing about the socket needs to change.
    /// <para><b>What carries over, and what cannot</b></para>
    /// The screen, the cursor and the scrollback come across, so the reader keeps looking at what
    /// they were looking at, now interpreted by the new rules. Graphics do NOT: the new terminal may
    /// have no bitmap at all, and there is no honest way to reinterpret a ReGIS plane as a Tektronix
    /// storage tube. A caller with a status bar should say so rather than leaving a picture to
    /// vanish unexplained.
    /// <para><b>It all happens on the pump</b></para>
    /// Copying a buffer and swapping the object the receive loop reads are both writes, and the pump
    /// is the single writer. Doing it from the UI thread while bytes were arriving would tear the
    /// buffer in a way no test would reproduce twice.
    /// </remarks>
    /// <param name="replacement">
    /// The new emulator, already built at the size it should be.
    /// </param>
    /// <returns>
    /// True when the screen was carried over; false when there was nothing to carry.
    /// </returns>
    public async Task<bool> ChangeEmulatorAsync(TerminalEmulatorBase replacement)
    {
        if (replacement == null) throw new ArgumentNullException(nameof(replacement));
        if (ReferenceEquals(replacement, Emulator)) return false;

        bool carried = false;

        await _pump.RunAsync(() =>
        {
            var outgoing = Emulator;

            // Unwire FIRST. A handler left on the old emulator would keep this session alive in its
            // event list and would keep answering for a terminal nobody is looking at any more.
            outgoing.Invalidated -= OnEmulatorInvalidated;
            outgoing.DataToSend -= OnEmulatorDataToSend;
            outgoing.FrameRequested -= OnFrameRequested;
            if (outgoing is IBreakSource outgoingBreaks)
            {
                outgoingBreaks.BreakRequested -= OnEmulatorBreakRequested;
            }

            if (outgoing is ITn3270EAware outgoingTn3270eKeys)
            {
                outgoingTn3270eKeys.Tn3270EKeyPressed -= OnEmulatorTn3270EKeyPressed;
            }

            replacement.GetBuffer().CopyFrom(outgoing.GetBuffer());

            var oldCursor = outgoing.GetCursor();
            var newCursor = replacement.GetCursor();
            newCursor.Row = Math.Min(oldCursor.Row, replacement.Height - 1);
            newCursor.Column = Math.Min(oldCursor.Column, replacement.Width - 1);
            carried = true;

            Emulator = replacement;
            UpdatePeriodicTick();

            Emulator.Invalidated += OnEmulatorInvalidated;
            WireEmulatorResponse();
            WireFrameRequests();

            // Publish at once, or the screen stays as the old terminal drew it until the host
            // happens to send something - which on an idle login prompt can be a long time.
            Emulator.PublishFrame();
        }).ConfigureAwait(false);

        ApplicationLogger.Log(LogCategory.Session, LogLevel.Info, "TerminalSession",
            $"Terminal changed to {replacement.GetType().Name} ({replacement.Width}x{replacement.Height})");

        EmulatorChanged?.Invoke(replacement);
        DisplayInvalidated?.Invoke();

        // The host is told the new geometry, because a fixed-geometry terminal may be a different
        // size from the one it was talking to a moment ago.
        var connection = _connection;
        if (connection != null)
        {
            try
            {
                await connection.ResizeTerminalAsync(replacement.Width, replacement.Height)
                    .ConfigureAwait(false);
            }
            catch (Exception ex)
            {
                ErrorOccurred?.Invoke(ex);
            }
        }

        return carried;
    }

    /// <summary>
    /// Changes the terminal's size and tells the host about it.
    /// </summary>
    /// <remarks>
    /// <para><b>Why this lives on the session</b></para>
    /// A resize is two things that must happen together: the emulator re-lays out its buffer, and
    /// whatever is on the other end is told the new size so a full-screen program repaints at it.
    /// The session is the only object that holds both, so doing it anywhere else means doing half
    /// of it.
    /// The emulator half runs ON THE PUMP. The pump is the single writer to the buffer, and a
    /// resize is the largest write there is - it rebuilds the grid and reflows every wrapped
    /// paragraph. Doing that from the UI thread while bytes were arriving would corrupt the buffer
    /// in a way no test would reproduce twice.
    /// A failure to tell the host is reported and swallowed. The terminal has already resized, and
    /// throwing here would leave the two halves disagreeing.
    /// </remarks>
    /// <param name="columns">
    /// New width in character cells.
    /// </param>
    /// <param name="rows">
    /// New height in character cells.
    /// </param>
    /// <returns>
    /// A task that completes once the emulator has resized and the host has been told.
    /// </returns>
    public async Task ResizeAsync(int columns, int rows)
    {
        if (columns <= 0 || rows <= 0) return;
        if (columns == Emulator.Width && rows == Emulator.Height) return;

        await _pump.RunAsync(() => Emulator.Resize(columns, rows)).ConfigureAwait(false);

        var connection = _connection;
        if (connection == null) return;

        try
        {
            await connection.ResizeTerminalAsync(columns, rows).ConfigureAwait(false);
        }
        catch (Exception ex)
        {
            ErrorOccurred?.Invoke(ex);
        }
    }

    /// <summary>
    /// Disconnects the current session.
    /// This is a user-initiated disconnect — events are unsubscribed before
    /// disconnecting so StatusChanged does NOT fire. The caller handles its
    /// own UI updates. Remote disconnects still fire StatusChanged through
    /// OnConnectionStatusChanged.
    /// </summary>
    public async Task DisconnectAsync()
    {
        if (_connection == null)
        {
            return;
        }

        // Unsubscribe BEFORE disconnecting so the connection's StatusChanged
        // event doesn't propagate through to the UI. The caller (ConnectToHost,
        // OnDisconnectClick, etc.) already handles UI updates explicitly.
        var conn = _connection;
        conn.StatusChanged -= OnConnectionStatusChanged;
        conn.DataReceived -= OnConnectionDataReceived;
        conn.ErrorOccurred -= OnConnectionError;
        if (conn is ITn3270EConnection tn3270eConn)
        {
            tn3270eConn.Tn3270EChanged -= OnConnectionTn3270EChanged;
            tn3270eConn.HostMessageReceived -= OnConnectionTn3270EHostMessage;
            OnConnectionTn3270EChanged(false);
        }

        if (conn is IPrintJobEndConnection printJobEndConn)
        {
            printJobEndConn.EndOfJobReceived -= OnConnectionEndOfJobReceived;
        }

        if (conn is IKeepaliveConnection keepaliveConn)
        {
            keepaliveConn.Keepalive.NopWritten -= OnKeepaliveNopWritten;
        }

        _connection = null;
        Title = "Terminal - Disconnected";

        // The StatusChanged event was unsubscribed above, so tell an emulator that shows the
        // connection (the 3270's line 25) here.
        TellEmulatorConnectionStatus(ConnectionStatus.Disconnected);

        try
        {
            await conn.DisconnectAsync();
        }
        finally
        {
            conn.Dispose();
        }
    }

    /// <summary>
    /// Sends user input to the remote host
    /// </summary>
    /// <param name="input">
    /// The text; on a block-mode terminal CR is the Enter key and TAB the Tab key.
    /// </param>
    /// <param name="cancellationToken">
    /// Cancels a send that waits on the connection.
    /// </param>
    /// <returns>
    /// Null when all of the input went out; else why the rest did not, in words. Only a block-mode
    /// terminal whose keyboard the host locks (the 3270) gives a reason: see
    /// <see cref="TypeIntoLocalKeyboardAsync"/>.
    /// </returns>
    public Task<string?> SendInputAsync(string input, CancellationToken cancellationToken = default)
    {
        // An IND$FILE transfer owns the tab: typing now would land in the middle of it.
        if (IsHostFileTransferRunning)
        {
            throw new InvalidOperationException(HostFileTransferRunningMessage);
        }

        // A block-mode terminal (the IBM 3270) does not put typed text on the line: it types into
        // its own fields, and only an attention key sends a record. Text from MCP and scripts
        // (SEND "HERC03\r") must therefore go through the same local keyboard a person uses,
        // or the host receives raw characters where it expects a 3270 record. CR is the Enter
        // key and TAB the Tab key; everything else is typed.
        if (Emulator is Terminal.Input.ILocalKeyboard localKeyboard)
        {
            return TypeIntoLocalKeyboardAsync(localKeyboard, input);
        }

        // Still one send pipeline: encode, then go through the byte path (see below).
        return SendBytesThenNoReasonAsync(input, cancellationToken);
    }

    private async Task<string?> SendBytesThenNoReasonAsync(string input, CancellationToken cancellationToken)
    {
        // The TERMINAL decides how text becomes bytes, not this method. A TDV line is 8-bit and a
        // modern host behind an ANSI session speaks UTF-8; sending UTF-8 to both — which is what
        // this used to do — puts two bytes on an ND line for every character above 0x7F.
        // Still one send pipeline: encode, then go through the byte path.
        await SendBytesAsync(Emulator.Profile.EncodeForTransport(input), cancellationToken).ConfigureAwait(false);
        return null;
    }

    /// <summary>
    /// Types text into a block-mode terminal's own keyboard (the IBM 3270): CR is the Enter key,
    /// TAB the Tab key, everything else is typed, and the keys run on the pump.
    /// </summary>
    /// <remarks>
    /// <para>
    /// A 3270 keyboard the host has locked refuses every typed key (GA23-0059-4 p. 3-3: after an
    /// attention key the keyboard stays locked until the host restores it). Until 29 November 2026
    /// SEND typed into a locked keyboard anyway: every character was refused, SEND said it had
    /// worked, and the text was simply gone (BUGS.md B29: TK5 sent no answer to CLEAR on the ISPF
    /// menu for over four minutes, so a SEND straight after it went nowhere).
    /// </para>
    /// <para>
    /// So before each piece of text and each Enter or Tab the lock is read on the session thread.
    /// That read waits for every key posted before it (the pump runs jobs in order), so it sees the
    /// state the previous Enter left. When the keyboard is locked nothing more is typed and the
    /// reason comes back in words. This never waits for the host: a host that stays silent cannot
    /// keep SEND (or the MCP call running it) from returning. WAITUNLOCK is the command that waits.
    /// </para>
    /// </remarks>
    /// <param name="localKeyboard">
    /// The terminal's keyboard.
    /// </param>
    /// <param name="input">
    /// The text.
    /// </param>
    /// <returns>
    /// Null when everything was typed; else what was typed and why the rest was not.
    /// </returns>
    private async Task<string?> TypeIntoLocalKeyboardAsync(Terminal.Input.ILocalKeyboard localKeyboard, string input)
    {
        var lockable = Emulator as Terminal.Input.IStatusLineTerminal;
        int start = 0;
        for (int i = 0; i <= input.Length; i++)
        {
            bool end = i == input.Length;
            char c = end ? '\0' : input[i];
            if (!end && c != '\r' && c != '\t')
            {
                continue;
            }

            if (i > start)
            {
                string? reason = lockable == null ? null : await RunOnSessionThreadAsync(() => lockable.KeyboardLockReason).ConfigureAwait(false);
                if (reason != null)
                {
                    return KeyboardLockedMessage(reason, start);
                }

                localKeyboard.HandleText(input.Substring(start, i - start));
            }

            if (!end)
            {
                // The Enter or Tab is not pressed on a locked keyboard either: SEND stops at the
                // first key the lock would refuse. Reset and the other named keys go through
                // SENDKEY, which this does not touch.
                string? reason = lockable == null ? null : await RunOnSessionThreadAsync(() => lockable.KeyboardLockReason).ConfigureAwait(false);
                if (reason != null)
                {
                    return KeyboardLockedMessage(reason, i);
                }

                localKeyboard.HandleKey(c == '\r' ? "Enter" : "Tab", false, false, false);
            }

            start = i + 1;
        }

        // The keys ran on the pump; wait for them, so a WAITFOR right after sees the result.
        await FlushAsync().ConfigureAwait(false);

        // A key typed where it may not go (a protected position, a full field) locks the keyboard
        // itself and every key after it in the same piece of text was refused. Only Reset clears
        // that, so it is reported rather than left for the next command to trip over. A lock the
        // last Enter caused (waiting for the host) is the normal end of a SEND and is not.
        string? after = lockable == null ? null : await RunOnSessionThreadAsync(() => lockable.KeyboardLockReason).ConfigureAwait(false);
        if (Commands.Builtin.Ibm3270LockReasons.OnlyResetClears(after))
        {
            return "typing locked the 3270 keyboard (" + after + "), so keys after that were refused; SENDKEY IBM.RESET clears it";
        }

        return null;
    }

    /// <summary>
    /// The words SEND gives when it stopped at a locked 3270 keyboard.
    /// </summary>
    /// <param name="reason">
    /// The lock, as IStatusLineTerminal.KeyboardLockReason gives it.
    /// </param>
    /// <param name="typed">
    /// How many characters of the input had gone in before it.
    /// </param>
    /// <returns>
    /// The message.
    /// </returns>
    public static string KeyboardLockedMessage(string reason, int typed)
    {
        return "the 3270 keyboard is locked (" + reason + "), so "
            + (typed == 0 ? "nothing was typed" : "only the first " + typed + " characters were typed")
            + ": a locked keyboard refuses every key. WAITUNLOCK waits for the host to unlock it; SENDKEY IBM.RESET clears a lock the operator caused";
    }

    /// <summary>
    /// Sends raw bytes to the remote host. This is the first-class way to send control
    /// bytes: ESC (0x1B) wakes a SINTRAN line and recovers a wedged one, so scripts and
    /// MCP need bare-byte sending, not just text (rule 2 of the MCP terminal-control rules
    /// in docs\MCP-AND-SCRIPTING.md).
    /// </summary>
    public async Task SendBytesAsync(ReadOnlyMemory<byte> data, CancellationToken cancellationToken = default)
    {
        if (_connection == null || !_connection.IsConnected)
        {
            throw new InvalidOperationException("Cannot send input when not connected");
        }

        if (IsHostFileTransferRunning)
        {
            throw new InvalidOperationException(HostFileTransferRunningMessage);
        }

        Volatile.Read(ref _dataLogger)?.LogOutgoing(data.Span);

        // THE single TX feed point for the protocol trace (user input path).
        ProtocolTrace.TraceOutgoing(data.Span);

        Interlocked.Add(ref _bytesSent, data.Length);

        await _connection.SendAsync(data, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>
    /// Writes text directly to the terminal display (for local messages).
    /// Callers are typically on the UI thread; the actual emulator mutation happens on
    /// the session pump, serialized with network data — the UI must never touch the
    /// emulator directly. Fire-and-forget: the display updates via Invalidated as usual.
    /// </summary>
    public void WriteToTerminal(string text)
    {
        // Verbatim string literals (@"...") embed whatever line endings the source file has on
        // disk — LF on Linux/macOS, CRLF on Windows. The emulator needs CRLF to render correctly,
        // so normalize bare LFs here on the local-write path. The network path is untouched.
        if (text.IndexOf('\n') >= 0)
        {
            text = text.Replace("\r\n", "\n").Replace("\n", "\r\n");
        }
        // Same encoding question as the send path: ProcessData takes WIRE bytes, so a local message
        // must be encoded the way this terminal's wire encodes text, not always as UTF-8.
        var bytes = Emulator.Profile.EncodeForTransport(text);
        _ = _pump.RunAsync(() => Emulator.ProcessData(bytes));
    }

    /// <summary>
    /// Completes when every data chunk received before this call has been processed by
    /// the emulator. Deterministic "the screen is now up to date" barrier for tests,
    /// screen reads and the script/MCP wait primitives — instead of Task.Delay guessing.
    /// </summary>
    public Task FlushAsync() => _pump.FlushAsync();

    /// <summary>
    /// Gets whether this session's connection can carry a break (IBreakConnection): telnet and
    /// TN3270 can, SSH, serial and a raw socket cannot.
    /// </summary>
    public bool CanSendBreak => _connection is IBreakConnection;

    /// <summary>
    /// Sends a break on the session thread, after any data already queued, so the host gets the
    /// data first (the same order as OnEmulatorBreakRequested).
    /// </summary>
    /// <returns>
    /// True when the break went to the connection; false when the connection cannot carry one or
    /// is not open.
    /// </returns>
    public Task<bool> SendBreakAsync() => _pump.RunAsync(() =>
    {
        if (_connection is IBreakConnection breakConnection && _connection.IsConnected)
        {
            ApplicationLogger.Log(LogCategory.Session, LogLevel.Debug, "TerminalSession", "Break sent");
            breakConnection.SendBreak();
            return true;
        }

        return false;
    });

    /// <summary>
    /// THE one place every key surface (the desktop keyboard, the on-screen keyboard, the SENDKEY
    /// command over scripts and MCP) gives a TDV key to the TDV 2200 graphics board while the
    /// board's cross-hair holds the keyboard.
    /// </summary>
    /// <remarks>
    /// While the cross-hair is up the main board hands every key's own keyboard code to the board
    /// and sends nothing to the host (main board U32 9794). The key is handed over on the session
    /// thread, the only thread allowed to change the emulator; whether the board holds the keyboard
    /// is read here as a snapshot, so a key pressed in the same instant the host ends the cross-hair
    /// still goes to the board, where it is dropped (TryTakeGraphicsBoardKey checks again).
    /// </remarks>
    /// <param name="gridPosition">
    /// The TDV key's grid position.
    /// </param>
    /// <param name="shift">
    /// True when Shift is held.
    /// </param>
    /// <param name="ctrl">
    /// True when Ctrl is held.
    /// </param>
    /// <returns>
    /// True when the key went to the board, so the surface must send nothing to the host.
    /// </returns>
    public bool TryGiveKeyToGraphicsBoard(string gridPosition, bool shift, bool ctrl)
    {
        // CLEAR (keyboard code FBh, Ctrl+F4 on the 4580) while a privacy message is up: the TDV
        // 2200 main board waits for exactly that code after ESC \ (U93 293E) and then removes the
        // message. Same surfaces, same session thread, so it is taken here too.
        // With no privacy message up the same code clears keyboard lamps 1 to 3 by the Clear Lamps
        // setting and sends nothing to the host (measured on the 9 S firmware, 23 December 2026,
        // docs/spec/TDV1200/ROM/measured-open-cases-2026-12-23.txt, case 5), unless the graphics
        // board holds the keyboard, which then gets the code below.
        if (Emulator is TDV2200Emulator terminal
            && (terminal.PrivacyMessage.IsActive || !terminal.GraphicsBoardHasKeyboard)
            && TDV2200Emulator.IsClearKey(gridPosition, shift, ctrl))
        {
            _ = _pump.RunAsync(() => { terminal.PressClearKeyCode(); });
            return true;
        }

        // The same for the TDV 2215: key G13 is CLEAR while its privacy message is up, whatever
        // presses it (the PC map's Alt+O, a click on the on-screen G13 key, SENDKEY G13). Ronny's
        // decision, 20 December 2026; BUGS.md B53. G13 comes from the "4024" layout file (961292 rev
        // 2, line 156, code FBh), which is why Tdv4024Keyboard answers here. That keyboard had no
        // photo or manual behind it and was unwired from the 2215's key surfaces 21 December 2026
        // (Ronny): the 2215 now types through the TDV 2200's 4580 path, where G13 is ORD. Only this
        // CLEAR rule is kept, on the same position G13.
        if (Emulator is TDV2215Emulator tdv2215 && tdv2215.PrivacyMessage.IsActive
            && Tdv4024Keyboard.IsClearKey(gridPosition, shift, ctrl))
        {
            _ = _pump.RunAsync(() => { tdv2215.PressClearKey(); });
            return true;
        }

        if (Emulator is not TDV2200Emulator board || !board.GraphicsBoardHasKeyboard) return false;

        _ = _pump.RunAsync(() => { board.TryTakeGraphicsBoardKey(gridPosition, shift, ctrl); });
        return true;
    }

    /// <summary>
    /// Presses one key of the "4024" keyboard and sends the host what the 2215 firmware sends for
    /// its code. No key surface calls this since 21 December 2026: a TDV 2215 types through the TDV
    /// 2200's registry (the 4580) again.
    /// </summary>
    /// <remarks>
    /// <para><b>The two steps</b></para>
    /// The keyboard turns the key into a code (<see cref="Tdv4024Keyboard.KeyboardCode(string, bool, bool, bool, bool)"/>, the layout
    /// file 961292 rev 2); the 2215 firmware turns the code into host bytes
    /// (<see cref="TDV2215Emulator.PressKeyboardCode"/>, key_code_dispatch 21BA). Ronny, 20 December
    /// 2026; BUGS.md B53. The TDV 2200 and the TDV 1200 do not come here.
    ///
    /// <para><b>Unwired 21 December 2026</b></para>
    /// The 4024 was taken to be the 2215's keyboard from a text chart of key-matrix names; there is
    /// no photo or manual of a 4024. Photos of a TDV 2215 keyboard (the Tandberg hardware folder)
    /// show the same shape as the 4580, and on the 4024 table G0 (ESC on the 4580) is DEL, so PC
    /// Escape sent 7F. Ronny had the desktop keyboard, the on-screen keyboard and SENDKEY of a 2215
    /// put back on the TDV 2200's path; this method and its tests are kept.
    ///
    /// <para><b>What is not done</b></para>
    /// A code whose handling is not read (LINE, PRINT, MODE twice) sends nothing and is written to the log
    /// with the reason; nothing is made up in its place. Ctrl with Shift sends the Ctrl code, and
    /// LOCK and CAPS are kept by the keyboard (<see cref="TDV2215Emulator.Keyboard4024"/>), both as
    /// the keyboard ROM does (961292 2.asm).
    /// </remarks>
    /// <param name="gridPosition">
    /// The key's grid position on the 4024's layout file. The 4580 uses the same kind of names for
    /// other keys (G0 is ESC on the 4580 and DEL on the 4024), so a 4580 position must not be passed.
    /// </param>
    /// <param name="shift">
    /// True when Shift is held.
    /// </param>
    /// <param name="ctrl">
    /// True when Ctrl is held.
    /// </param>
    /// <returns>
    /// True when the session is a TDV 2215 and the key was taken (the surface must send nothing
    /// itself); false for any other terminal, which goes on its usual way. The key is handled on
    /// the session thread after this returns.
    /// </returns>
    public bool TryPressTdv2215Key(string gridPosition, bool shift, bool ctrl)
    {
        if (Emulator is not TDV2215Emulator) return false;

        _ = PressTdv2215KeyAndLogFailureAsync(gridPosition, shift, ctrl);
        return true;
    }

    // The desktop surfaces do not wait for the press; a failure to send (the line is down) is logged
    // here instead of being lost in a task nobody looks at.
    private async Task PressTdv2215KeyAndLogFailureAsync(string gridPosition, bool shift, bool ctrl)
    {
        try
        {
            await PressTdv2215KeyAsync(gridPosition, shift, ctrl).ConfigureAwait(false);
        }
        catch (InvalidOperationException notSent)
        {
            ApplicationLogger.Log(LogCategory.Session, LogLevel.Warn, "TerminalSession",
                "TDV 2215 key " + gridPosition + " not sent: " + notSent.Message);
        }
    }

    /// <summary>
    /// The waiting form of <see cref="TryPressTdv2215Key"/>: presses one key of the TDV 2215's own
    /// keyboard and gives back what it did.
    /// </summary>
    /// <param name="gridPosition">
    /// The key's grid position.
    /// </param>
    /// <param name="shift">
    /// True when Shift is held.
    /// </param>
    /// <param name="ctrl">
    /// True when Ctrl is held.
    /// </param>
    /// <returns>
    /// Null when the session is not a TDV 2215 (the caller goes on its usual way). Otherwise what the
    /// key did: the outcome, the bytes sent and, when nothing could be done, why.
    /// </returns>
    public async Task<Tdv2215KeyPress?> PressTdv2215KeyAsync(string gridPosition, bool shift, bool ctrl)
    {
        if (Emulator is not TDV2215Emulator tdv2215) return null;

        Tdv2215KeyPress press = await _pump.RunAsync(() =>
        {
            if (!Tdv4024Keyboard.HasKey(gridPosition) && !Tdv4024Keyboard.IsSpecialKey(gridPosition))
            {
                return new Tdv2215KeyPress(Tdv2215KeyOutcome.NotKnown, Array.Empty<byte>(),
                    "there is no key at " + gridPosition + " on the 4024 keyboard");
            }

            // SHIFT, LOCK, CTRL and CAPS pressed on their own change the keyboard's own state and
            // send the terminal nothing (961292 2.asm CheckSpecialKeys).
            Tdv4024KeyboardState keyboard = tdv2215.Keyboard4024;
            if (keyboard.PressSpecialKey(gridPosition))
            {
                return new Tdv2215KeyPress(Tdv2215KeyOutcome.Nothing, Array.Empty<byte>(), null);
            }

            // Shift held with the key: the ROM's DoSHIFT has run, which lets LOCK go.
            if (shift) keyboard.ShiftWasHeld(ctrl);

            int code;
            try
            {
                code = Tdv4024Keyboard.KeyboardCode(gridPosition, shift, ctrl, keyboard.LockOn, keyboard.CapsOn);
            }
            catch (NotSupportedException unsettled)
            {
                return new Tdv2215KeyPress(Tdv2215KeyOutcome.NotKnown, Array.Empty<byte>(), unsettled.Message);
            }

            // The layout file says the key is not used with these modifiers: the keyboard sends
            // nothing, so the terminal has nothing to do.
            if (code < 0) return new Tdv2215KeyPress(Tdv2215KeyOutcome.Nothing, Array.Empty<byte>(), null);

            var output = new System.Collections.Generic.List<byte>(8);
            Tdv2215KeyOutcome outcome = tdv2215.PressKeyboardCode(code, output, out string? reason);
            return new Tdv2215KeyPress(outcome, output.ToArray(), reason);
        }).ConfigureAwait(false);

        if (press.Outcome == Tdv2215KeyOutcome.NotKnown)
        {
            ApplicationLogger.Log(LogCategory.Session, LogLevel.Warn, "TerminalSession",
                "TDV 2215 key " + gridPosition + (shift ? " with Shift" : string.Empty) + (ctrl ? " with Ctrl" : string.Empty)
                + ": nothing sent, " + press.Reason + " (BUGS.md B53)");
        }
        else if (press.Outcome == Tdv2215KeyOutcome.Sent)
        {
            await SendBytesAsync(press.Bytes).ConfigureAwait(false);
        }
        else if (press.Outcome == Tdv2215KeyOutcome.Break)
        {
            // BREAK sets bit 4 of register 5 of the line chip (00D6); RetroTerm's break is the
            // connection's own (telnet BREAK), the one the session already has.
            await SendBreakAsync().ConfigureAwait(false);
        }

        return press;
    }

    /// <summary>
    /// Runs a job on the session pump thread, serialized with data processing.
    /// This is THE safe way to read or mutate the emulator/buffer from any other
    /// thread (UI snapshots, MCP screen reads, script wait checks).
    /// </summary>
    public Task RunOnSessionThreadAsync(Action job) => _pump.RunAsync(job);

    /// <summary>
    /// Value-returning variant of <see cref="RunOnSessionThreadAsync(Action)"/>.
    /// </summary>
    /// <remarks>
    /// <para><b>Overload trap, found 4 August 2026</b></para>
    /// An expression lambda whose body returns a value binds to THIS generic overload, not to the
    /// Action one, even when the caller only wanted the side effect. The case that found it was a
    /// one-line lambda calling <c>tcs.TrySetResult(x)</c> passed to <c>RunAsync</c>: TrySetResult
    /// returns bool, so the call bound to the generic overload again and the stack overflowed.
    /// When the job is meant to run for its effect, write it as a statement lambda with braces so
    /// it is an Action.
    /// </remarks>
    public Task<T> RunOnSessionThreadAsync<T>(Func<T> job) => _pump.RunAsync(job);

    /// <summary>
    /// Takes a consistent snapshot of the rendered screen (text + cursor), executed on
    /// the session pump thread so it can never race the emulator. All bytes received
    /// before this call are processed before the snapshot is taken.
    /// </summary>
    public Task<ScreenSnapshot> ReadScreenAsync(bool stripTrailingBlanks = true)
    {
        return _pump.RunAsync(() => SnapshotOnSessionThread(stripTrailingBlanks));
    }

    /// <summary>
    /// The live screen as a self-contained HTML page, in the colours the tab is drawn in, with
    /// underline, reverse video and blink (ScreenHtmlWriter). Taken on the session pump, so every
    /// byte received before the call is on it.
    /// </summary>
    /// <returns>
    /// The page.
    /// </returns>
    public Task<string> ReadScreenHtmlAsync()
    {
        return _pump.RunAsync(() =>
        {
            var emulator = Emulator;
            var frame = new Terminal.Rendering.ScreenFrame();
            emulator.CaptureLiveScreen(frame);
            return Terminal.Rendering.ScreenHtmlWriter.Write(frame, emulator.DisplayTheme, emulator.GraphicsColorMap,
                "RetroTerm screen - " + emulator.Profile.Name);
        });
    }

    /// <summary>
    /// How the live screen looks, as text: each run of cells with its colours as the tab draws
    /// them and its style, and on a screen made of fields whether it is protected or input
    /// (ScreenHtmlWriter.WriteLook). Taken on the session pump.
    /// </summary>
    /// <returns>
    /// The lines; empty for a plain screen with no fields.
    /// </returns>
    public Task<string> ReadScreenLookAsync()
    {
        return _pump.RunAsync(() =>
        {
            var emulator = Emulator;
            var frame = new Terminal.Rendering.ScreenFrame();
            emulator.CaptureLiveScreen(frame);
            System.Func<int, int, bool?>? isProtected = null;
            if (emulator is Terminal.Input.IFieldScreen fields)
            {
                isProtected = fields.IsProtectedAt;
            }
            return Terminal.Rendering.ScreenHtmlWriter.WriteLook(frame, emulator.DisplayTheme, emulator.GraphicsColorMap,
                isProtected);
        });
    }

    /// <summary>
    /// The screen as <see cref="ReadScreenAsync"/> returns it. MUST run on the session pump.
    /// </summary>
    /// <param name="stripTrailingBlanks">
    /// Whether blanks at the end of each row are left out.
    /// </param>
    /// <returns>
    /// The screen now.
    /// </returns>
    internal ScreenSnapshot SnapshotOnSessionThread(bool stripTrailingBlanks = true)
    {
        var buffer = Emulator.GetBuffer();
        var cursor = Emulator.GetCursor();
        return new ScreenSnapshot(
            Terminal.Buffer.ScreenReader.GetScreenText(buffer, stripTrailingBlanks),
            cursor.Row,
            cursor.Column,
            buffer.Width,
            buffer.Height);
    }

    private void OnConnectionStatusChanged(ConnectionStatus status)
    {
        // Raise event for UI
        StatusChanged?.Invoke(status);
        TellEmulatorConnectionStatus(status);

        // Handle automatic cleanup on disconnection
        if (status == ConnectionStatus.Disconnected)
        {
            CleanupConnection();

            // Only remote/unexpected drops reach here (user-initiated disconnects
            // unsubscribed before disconnecting) — notify scripts and MCP clients.
            ConnectionLost?.Invoke("Connection closed by remote host");
        }
    }

    /// <summary>
    /// Connection DataReceived handler — runs on the network receive thread.
    /// Does NOTHING except hand the bytes to the session pump (copied into a pooled
    /// buffer, because the connection reuses its read buffer as soon as we return).
    /// All routing and emulation happens on the pump thread in ProcessReceivedData.
    /// </summary>
    private void OnConnectionDataReceived(ReadOnlyMemory<byte> data)
    {
        // Count arrival on the network thread — this timestamps when bytes actually
        // came in, independent of how far behind the emulator might be.
        Interlocked.Add(ref _bytesReceived, data.Length);
        Interlocked.Exchange(ref _lastReceiveStopwatchTicks, System.Diagnostics.Stopwatch.GetTimestamp());

        _pump.PostData(data.Span);
    }

    /// <summary>
    /// Processes one received chunk — runs on the session pump thread, the single
    /// writer for the emulator/buffer. This is the old OnConnectionDataReceived body,
    /// unchanged in logic, just moved off the network thread.
    /// </summary>
    private void ProcessReceivedData(ReadOnlySpan<byte> data)
    {
        // Log raw incoming data before processing
        Volatile.Read(ref _dataLogger)?.LogIncoming(data);

        // Forward the raw stream to observers (MCP client). Copy only when someone
        // listens — the span points into a pooled buffer that is recycled after this
        // method returns, so subscribers get their own array.
        var observers = DataReceived;
        if (observers != null)
        {
            observers(data.ToArray());
        }

        // Route to OPCOM handler if active (highest priority)
        var opcom = _opcomHandler;
        if (opcom != null && opcom.IsActive)
        {
            opcom.ProcessIncomingData(data);
            // If pass-through enabled, also forward to emulator
            if (opcom.PassThrough)
            {
                Emulator.ProcessData(data);
            }
            return;
        }

        // Route to file transfer handler if transfer is active
        if (_isTransferActive && _transferHandler != null)
        {
            _transferHandler.ProcessIncomingData(data);
            return;
        }

        // Kermit auto-detect: scan for Send-Init packet when not transferring
        if (KermitAutoDetectEnabled)
        {
            ScanForKermitSendInit(data);
        }

        // THE single RX feed point for the protocol trace. Bytes arrive here already
        // de-escaped by the transport, and have not yet been consumed by the emulator, so this
        // is the one place that sees the true host-to-terminal stream exactly once.
        ProtocolTrace.TraceIncoming(data);

        // A connection that answers the host for each record (TN3270E RESPONSES, RFC 2355
        // section 10.4.1) is told when the record starts and how it went, here on the pump, so
        // anything the emulator sends while applying it is known to be that record's reply.
        if (_connection is IHostRecordResponseConnection responder)
        {
            ProcessHostRecord(responder, data);
            CheckAutoReplies();
            return;
        }

        // Business logic: route incoming data to the emulator
        Emulator.ProcessData(data);

        // Automatic replies look at the screen the data just drew (TerminalSession.AutoReply.cs).
        CheckAutoReplies();
    }

    /// <summary>
    /// Applies one host record and gives its outcome to the connection, on the pump thread.
    /// </summary>
    /// <param name="responder">
    /// The connection that answers the host.
    /// </param>
    /// <param name="record">
    /// One whole host record (the connection raises DataReceived once per record).
    /// </param>
    private void ProcessHostRecord(IHostRecordResponseConnection responder, ReadOnlySpan<byte> record)
    {
        HostRecordResponseRequest request = responder.HostRecordStarting();
        HostRecordOutcome? outcome = null;
        try
        {
            // The emulator learns what the host asked to hear before it sees the record: a
            // printer that is not ready refuses a record only when the host will be told.
            if (Emulator is IHostRecordOutcomeTerminal asked)
            {
                asked.HostRecordResponseRequested(request);
            }

            Emulator.ProcessData(record);
            if (Emulator is IHostRecordOutcomeTerminal reporter)
            {
                outcome = reporter.LastRecordOutcome;
            }
        }
        finally
        {
            // Null when the emulator cannot say or threw: the connection sends no response and
            // says so, rather than answer for a record nobody checked.
            responder.HostRecordProcessed(outcome);
        }
    }

    /// <summary>
    /// Applies one TN3270E SCS-DATA record on the pump thread and gives its outcome to the
    /// connection, as <see cref="ProcessHostRecord"/> does for a 3270 record.
    /// </summary>
    /// <param name="responder">
    /// The connection that answers the host.
    /// </param>
    /// <param name="record">
    /// The SCS data, without the TN3270E header.
    /// </param>
    private void ProcessScsRecord(IHostRecordResponseConnection responder, ReadOnlySpan<byte> record)
    {
        ProtocolTrace.TraceIncomingScs(record);
        HostRecordResponseRequest request = responder.HostRecordStarting();
        HostRecordOutcome? outcome = null;
        try
        {
            if (Emulator is ITn3270EAware aware)
            {
                // As for a 3270 record: the response flag first (ProcessHostRecord).
                if (Emulator is IHostRecordOutcomeTerminal asked)
                {
                    asked.HostRecordResponseRequested(request);
                }

                aware.Tn3270EHostMessageReceived(Tn3270EHostMessage.ScsData, record);
                if (Emulator is IHostRecordOutcomeTerminal reporter)
                {
                    outcome = reporter.LastRecordOutcome;
                }
            }
            else
            {
                // Nobody can print it. Said; the null outcome makes the connection send no
                // response and say that too, rather than answer for data nobody looked at.
                ApplicationLogger.Log(LogCategory.Session, LogLevel.Warn, "TerminalSession",
                    "TN3270E SCS-DATA dropped: the emulator does not take TN3270E messages");
            }
        }
        finally
        {
            responder.HostRecordProcessed(outcome);
        }
    }

    /// <summary>
    /// Scans for a Kermit Send-Init (S) packet in the data stream.
    /// Zero-allocation scan using Span.
    /// Packet format: SOH LEN SEQ TYPE DATA CHECK CR
    /// Type-1 checksum: sum of bytes from LEN to end-of-DATA, mod 64, + 32.
    /// </summary>
    internal void ScanForKermitSendInit(ReadOnlySpan<byte> data)
    {
        const byte SOH = 0x01;

        for (int i = 0; i < data.Length; i++)
        {
            if (data[i] != SOH) continue;

            // Need at least SOH + LEN + SEQ + TYPE = 4 bytes
            if (i + 3 >= data.Length) break;

            int lenField = data[i + 1] - 32; // unchar
            if (lenField < 3) continue; // minimum: SEQ + TYPE + CHECK

            int totalPacketLen = 1 + 1 + lenField; // SOH + LEN + (lenField bytes: SEQ+TYPE+DATA+CHECK)
            if (i + totalPacketLen > data.Length) continue;

            byte typeChar = data[i + 3]; // TYPE field
            if (typeChar != (byte)'S') continue; // Not a Send-Init

            // Verify type-1 checksum: sum bytes from LEN through last DATA byte (not CHECK)
            // LEN field tells how many bytes follow it (SEQ+TYPE+DATA+CHECK).
            // Checksum covers: LEN byte (1) + SEQ + TYPE + DATA = 1 + (lenField - 1) = lenField bytes
            int checksumBytes = lenField; // LEN + (lenField-1) bytes after LEN, excluding CHECK
            int sum = 0;
            for (int j = 0; j < checksumBytes; j++)
            {
                sum += data[i + 1 + j]; // start at LEN byte
            }
            int expected = (sum + ((sum & 192) >> 6)) & 63;
            int actual = data[i + 1 + checksumBytes] - 32; // CHECK byte, unchar'd

            if (expected == actual)
            {
                KermitSendInitDetected?.Invoke();
                return; // Only fire once per data chunk
            }
        }
    }

    private void OnConnectionError(Exception ex)
    {
        // Raise event for UI
        ErrorOccurred?.Invoke(ex);
    }

    private void OnEmulatorInvalidated()
    {
        // Raise event for UI to refresh display
        DisplayInvalidated?.Invoke();
    }

    private void CleanupConnection()
    {
        if (_connection == null)
        {
            return;
        }

        // Unsubscribe from events
        _connection.StatusChanged -= OnConnectionStatusChanged;
        _connection.DataReceived -= OnConnectionDataReceived;
        _connection.ErrorOccurred -= OnConnectionError;
        if (_connection is ITn3270EConnection tn3270e)
        {
            tn3270e.Tn3270EChanged -= OnConnectionTn3270EChanged;
            tn3270e.HostMessageReceived -= OnConnectionTn3270EHostMessage;
        }

        if (_connection is IPrintJobEndConnection printJobEnd)
        {
            printJobEnd.EndOfJobReceived -= OnConnectionEndOfJobReceived;
        }

        if (_connection is IKeepaliveConnection keepalive)
        {
            keepalive.Keepalive.NopWritten -= OnKeepaliveNopWritten;
        }

        // Dispose connection
        _connection.Dispose();
        _connection = null;

        // Update title
        Title = "Terminal - Disconnected";
    }

    /// <summary>
    /// Starts a file transfer using the specified handler
    /// </summary>
    public async Task StartFileTransferAsync(
        IFileTransferHandler handler,
        TransferDirection direction,
        string[] paths,
        CancellationToken ct)
    {
        if (_connection == null || !_connection.IsConnected)
            throw new InvalidOperationException("Cannot start file transfer when not connected");

        if (IsTransferActive)
            throw new InvalidOperationException("A file transfer is already in progress");

        _transferHandler = handler;

        // Subscribe to handler events
        _transferHandler.ProgressChanged += OnTransferProgressChanged;
        _transferHandler.TransferCompleted += OnTransferCompleted;

        _isTransferActive = true;
        TransferStateChanged?.Invoke(true);

        // Create the send delegate that routes through the connection
        var connection = _connection;
        // Fully qualified: the Transfer.SendBytesAsync DELEGATE TYPE would otherwise
        // collide with this class's SendBytesAsync METHOD.
        Transfer.SendBytesAsync sendDelegate = async (data, token) =>
        {
            if (connection.IsConnected)
            {
                Volatile.Read(ref _dataLogger)?.LogOutgoing(data.Span);
                Interlocked.Add(ref _bytesSent, data.Length);
                await connection.SendAsync(data.ToArray(), token).ConfigureAwait(false);
            }
        };

        try
        {
            if (direction == TransferDirection.Send)
                await handler.StartSendAsync(paths, sendDelegate, ct).ConfigureAwait(false);
            else
                await handler.StartReceiveAsync(paths[0], sendDelegate, ct).ConfigureAwait(false);
        }
        catch (Exception)
        {
            CleanupTransfer();
            throw;
        }
    }

    /// <summary>
    /// Cancels the active file transfer
    /// </summary>
    public void CancelFileTransfer()
    {
        _transferHandler?.Cancel();
    }

    private void OnTransferProgressChanged(TransferProgress progress)
    {
        TransferProgressChanged?.Invoke(progress);
    }

    private void OnTransferCompleted(TransferProgress progress)
    {
        CleanupTransfer();
        TransferProgressChanged?.Invoke(progress);
    }

    private void CleanupTransfer()
    {
        if (_transferHandler != null)
        {
            _transferHandler.ProgressChanged -= OnTransferProgressChanged;
            _transferHandler.TransferCompleted -= OnTransferCompleted;
            _transferHandler = null;
        }

        _isTransferActive = false;
        TransferStateChanged?.Invoke(false);
    }

    // ==================== OPCOM Handler ====================

    /// <summary>
    /// Attaches an OPCOM handler to this session. While attached, the handler
    /// intercepts all incoming serial data (with optional pass-through to emulator).
    /// </summary>
    public void AttachOpcomHandler(IOpcomHandler handler)
    {
        if (handler == null) throw new ArgumentNullException(nameof(handler));
        if (IsTransferActive)
            throw new InvalidOperationException("Cannot attach OPCOM handler during file transfer");

        _opcomHandler = handler;

        // Create a send delegate that routes through the connection
        var connection = _connection;
        // Fully qualified: the Transfer.SendBytesAsync DELEGATE TYPE would otherwise
        // collide with this class's SendBytesAsync METHOD.
        Transfer.SendBytesAsync sendDelegate = async (data, token) =>
        {
            if (connection?.IsConnected == true)
            {
                Volatile.Read(ref _dataLogger)?.LogOutgoing(data.Span);
                Interlocked.Add(ref _bytesSent, data.Length);
                await connection.SendAsync(data.ToArray(), token).ConfigureAwait(false);
            }
        };

        handler.Activate(sendDelegate);
    }

    /// <summary>
    /// Detaches the OPCOM handler from this session.
    /// </summary>
    public void DetachOpcomHandler()
    {
        var handler = _opcomHandler;
        _opcomHandler = null;
        handler?.Deactivate();
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        // Cancel any active transfer
        if (_isTransferActive)
        {
            try { CancelFileTransfer(); }
            catch { /* ignore */ }
            CleanupTransfer();
        }

        // Unsubscribe from emulator events FIRST to prevent async void handler crashes
        if (Emulator != null)
        {
            Emulator.Invalidated -= OnEmulatorInvalidated;
            Emulator.DataToSend -= OnEmulatorDataToSend;
            Emulator.FrameRequested -= OnFrameRequested;
            if (Emulator is IBreakSource breaks)
            {
                breaks.BreakRequested -= OnEmulatorBreakRequested;
            }

            if (Emulator is ITn3270EAware tn3270eKeys)
            {
                tn3270eKeys.Tn3270EKeyPressed -= OnEmulatorTn3270EKeyPressed;
            }

            // Nothing TDV-specific to unsubscribe any more: TDV replies come through DataToSend
            // like everything else, and that handler is removed just above.
        }

        // Disconnect if still connected
        if (_connection != null)
        {
            try
            {
                DisconnectAsync().GetAwaiter().GetResult();
            }
            catch
            {
                // Ignore disconnect errors during disposal
            }
        }

        // Stop the tick timer before the pump goes, so it posts nothing to a closed pump.
        _periodicTimer?.Dispose();
        _periodicTimer = null;

        // Stop the pump AFTER disconnecting so no more data can arrive; it drains
        // what is queued (returning pooled buffers) and exits on its own.
        _pump.Dispose();

        _disposed = true;
    }
}

