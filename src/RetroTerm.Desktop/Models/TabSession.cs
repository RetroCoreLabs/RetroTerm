//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Desktop.Controls;
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Desktop.Models;

/// <summary>
/// Groups all per-tab state into one container.
/// No business logic — just ownership of session, control, and logger.
/// </summary>
public sealed class TabSession : IDisposable
{
    public Guid Id { get; }
    public TerminalSession Session { get; }
    public TerminalControl Control { get; }
    public string? Host { get; set; }
    public string? EmulatorType { get; set; }
    public FileSessionDataLogger? Logger { get; set; }

    /// <summary>
    /// Whether this tab shows the special-keys bar. A live switch while the emulator is in use,
    /// flipped from the View menu for this tab only: nothing is saved and nothing is remembered
    /// (Ronny, 30 November 2026: "its a thing you enable/disable while you use the emulator. not
    /// store or remember"). Every new tab starts with it off, and a reconnect leaves it as it is.
    /// Changing it raises ShowSpecialKeysChanged.
    /// </summary>
    public bool ShowSpecialKeys
    {
        get => _showSpecialKeys;
        set
        {
            if (_showSpecialKeys == value)
            {
                return;
            }

            _showSpecialKeys = value;
            ShowSpecialKeysChanged?.Invoke();
        }
    }

    /// <summary>
    /// Raised when ShowSpecialKeys changes, so the window can show or hide the bar.
    /// </summary>
    public event Action? ShowSpecialKeysChanged;

    private bool _showSpecialKeys;

    /// <summary>
    /// Stores the last connection parameters for reconnect support.
    /// </summary>
    /// <remarks>
    /// Setting this also applies the parameters that describe the DISPLAY rather than the
    /// connection - today just whether the window drives the terminal size.
    /// It happens here on purpose. Five different paths assign this - quick connect, a saved
    /// connection, a reconnect, a script and MCP - and applying the setting at each of them would
    /// mean five chances to forget one. That is the two-surface trap the repository already has a
    /// rule about, and the fix is the same: put the behaviour where it cannot be skipped.
    /// </remarks>
    public ConnectionFactory.ConnectionParameters? LastConnectionParameters
    {
        get => _lastConnectionParameters;
        set
        {
            _lastConnectionParameters = value;

            // Null means "whatever this terminal should do", which is what the control already
            // defaults to, so a connection that says nothing changes nothing. Set on the SESSION,
            // which hands it to the control (OnAutoResizeChanged): CONNECT sets the same property,
            // so a script or MCP connect and a window connect reach the control the same way.
            Session.AutoResize = value?.FollowWindowSize;
            Control.FollowWindowSize = Session.AutoResize;

            // The Keyboard tab's two key settings, applied here for the same reason and with the
            // same consequence if they were not: a connection opened by one of the five paths
            // would send BS where the host wanted DEL, and only on that path.
            // False when there are no parameters, which is what every key sent before the setting
            // existed.
            // Null passes through: the canvas then asks the emulator's profile, so a TDV sends DEL
            // and a VT sends BS without the connection having to say so.
            Control.BackspaceSendsDel = value?.BackspaceSendsDel;
            Control.DeleteSendsDel = value?.DeleteSendsDel ?? false;

            // The 3270 code page, through the same ONE behaviour the CODEPAGE command uses, on the
            // session's thread (SessionPump.cs, the thread rule). Null leaves the terminal on 037.
            // The same helper the headless session host and CONNECT use (Ibm3270ConnectionSettings).
            if (value?.CodePage is int codePage && Session.Emulator is Core.Terminal.Input.ICodePageTerminal)
            {
                _ = Core.Configuration.Ibm3270ConnectionSettings.ApplyCodePageAsync(Session, codePage);
            }

            // What a double click does on a 3270 (null keeps the terminal's default, press Enter;
            // read on the UI thread by the canvas, so it is set here and not on the session
            // thread), and the card reader SUBMIT sends to (no port means no reader, and SUBMIT
            // refuses). One rule for every way a tab is opened: the same helper the headless host
            // and CONNECT use.
            Core.Configuration.Ibm3270ConnectionSettings.ApplyToSession(Session, value);

            // Every tab, whatever its terminal: where a printed screen goes (PRINTSCREEN, the View
            // menu, a 3270 host's Start Print), into the connection's printer folder, named after
            // the connection, and what happens after a PDF is made (its print setting). The
            // after-print window is posted to the UI thread and never waited on.
            Session.PrintOutputs = (word, byPerson) =>
                Printing.PrinterJobOutputFactory.ForScreenPrint(word, value, byPerson, ShowAfterPrint);

            // A 3287 printer connection: where its jobs go and when a job ends, from the
            // connection's Printer tab. Applied on the session thread, like the code page.
            if (value != null && Session.Emulator is RetroTerm.Ibm3270.Ibm3287PrinterEmulator printer)
            {
                IPrintJobOutput output = Printing.PrinterJobOutputFactory.Create(value, null, ShowAfterPrint);
                int? quietSeconds = value.PrinterQuietSeconds;
                _ = Session.RunOnSessionThreadAsync(() => printer.Configure(output, quietSeconds));
                StartQuietTimeCheck(printer.RetryWhenNotReady, printer.CheckQuietTime);
            }

            // A Hercules line printer on a socket: the same Printer tab settings, the same rule.
            if (value != null && Session.Emulator is RetroTerm.Ibm3270.LinePrinterEmulator linePrinter)
            {
                IPrintJobOutput output = Printing.PrinterJobOutputFactory.Create(value, null, ShowAfterPrint);
                int? quietSeconds = value.PrinterQuietSeconds;
                _ = Session.RunOnSessionThreadAsync(() => linePrinter.Configure(output, quietSeconds));
                StartQuietTimeCheck(linePrinter.RetryWhenNotReady, linePrinter.CheckQuietTime);
            }
        }
    }

    private ConnectionFactory.ConnectionParameters? _lastConnectionParameters;

    // The after-print window for a PDF this tab just made (print setting Ask). Called on the
    // session thread; the window is posted to the UI thread and nothing waits for it.
    private static void ShowAfterPrint(string path) => Views.PrintedPdfWindow.ShowFor(path, new Printing.PrintedFiles());

    // Ticks once a second while this tab is a printer (3287 or line printer), so a print job ends
    // after the quiet time. A thread-pool timer: it only posts the check to the session thread,
    // which does the work.
    private System.Threading.Timer? _quietTimeTimer;

    private void StartQuietTimeCheck(Func<DateTime, bool> retryWhenNotReady, Func<DateTime, bool> checkQuietTime)
    {
        if (_quietTimeTimer != null)
        {
            return;
        }

        _quietTimeTimer = new System.Threading.Timer(
            _ => _ = Session.RunOnSessionThreadAsync(() =>
            {
                // A not-ready printer tries its waiting jobs again first, so a job the quiet time
                // ends now goes behind them.
                retryWhenNotReady(DateTime.UtcNow);
                checkQuietTime(DateTime.UtcNow);
            }),
            null,
            TimeSpan.FromSeconds(1),
            TimeSpan.FromSeconds(1));
    }

    /// <summary>
    /// The currently applied color preset name (session-only, not saved to config).
    /// </summary>
    public string? ColorPreset { get; set; }

    /// <summary>
    /// The colours the user picked from THIS tab's context menu, or null when they have not. While
    /// set it outranks the connection's colours, the Preferences default and the window theme, and
    /// the tab no longer follows theme or default changes. "Default" in the menu clears it.
    /// Session-only, like <see cref="ColorPreset"/>.
    /// </summary>
    public RetroTerm.Desktop.Themes.ResolvedTerminalColours? TabColourOverride { get; set; }

    /// <summary>
    /// The colours the terminal is drawing with now, whichever rule chose them. The tab menu reads
    /// it to tick the right entry, and to build "single phosphor" on top of what is showing.
    /// </summary>
    public RetroTerm.Desktop.Themes.ResolvedTerminalColours? CurrentColours { get; set; }

    /// <summary>
    /// When true, suppress "Connection closed" dialogs. Used during SSH host key
    /// verification where a rejected key causes a disconnect that should not show
    /// a spurious error dialog.
    /// </summary>
    public bool SuppressDisconnectDialog { get; set; }

    public event Action? TitleChanged;

    public TabSession(TerminalSession session, TerminalControl control)
    {
        Id = Guid.NewGuid();
        Session = session ?? throw new ArgumentNullException(nameof(session));
        Control = control ?? throw new ArgumentNullException(nameof(control));
        Control.FollowWindowSize = Session.AutoResize;
        Session.AutoResizeChanged += OnAutoResizeChanged;

        // The window drives the terminal size. Handed straight to the session, which resizes the
        // emulator on its pump and tells the host - neither of which is the UI's business.
        // Fire-and-forget on purpose: a resize must not block laying the window out, and the
        // session reports its own failures through ErrorOccurred. The control only asks when the
        // terminal follows the window (TerminalSizeChoices.FollowsWindow).
        Control.TerminalResizeRequested += OnTerminalResizeRequested;

        // Until a connection says otherwise (LastConnectionParameters), prints go to the default
        // printer folder with the default print setting, so the View menu works on every tab.
        Session.PrintOutputs = (word, byPerson) => Printing.PrinterJobOutputFactory.ForScreenPrint(word, null, byPerson, ShowAfterPrint);
    }

    private void OnTerminalResizeRequested(int columns, int rows) => _ = Session.ResizeAsync(columns, rows);

    // The session's auto resize setting changed - by CONNECT from a script or MCP, which run off
    // the UI thread, or by LastConnectionParameters on it. The control lays itself out again when
    // the value changes, which may only happen on the UI thread.
    private void OnAutoResizeChanged()
    {
        if (global::Avalonia.Threading.Dispatcher.UIThread.CheckAccess())
        {
            Control.FollowWindowSize = Session.AutoResize;
            return;
        }

        global::Avalonia.Threading.Dispatcher.UIThread.Post(() => Control.FollowWindowSize = Session.AutoResize);
    }

    public string Title
    {
        get
        {
            if (!string.IsNullOrEmpty(Host) && !string.IsNullOrEmpty(EmulatorType))
                return $"{Host} ({EmulatorType})";
            if (!string.IsNullOrEmpty(EmulatorType) && IsConnected)
                return EmulatorType;
            return "RetroTerm";
        }
    }

    public bool IsConnected => Session.IsConnected;

    /// <summary>
    /// True when scripts/console commands may target this tab. The WELCOME tab — a
    /// tab that has never been connected to anything — is NOT a script target
    /// (Ronny 2026-08-05): it only shows the welcome message, and the "Run on"
    /// picker and active-tab resolution must skip it. A tab whose connection
    /// DROPPED stays targetable (reconnect scripts).
    /// </summary>
    public bool IsScriptTargetable => IsConnected || LastConnectionParameters != null;

    public void NotifyTitleChanged()
    {
        TitleChanged?.Invoke();
    }

    public void Dispose()
    {
        _quietTimeTimer?.Dispose();
        _quietTimeTimer = null;
        Session.AutoResizeChanged -= OnAutoResizeChanged;
        Control.TerminalResizeRequested -= OnTerminalResizeRequested;

        if (Logger != null)
        {
            Session.DataLogger = null;
            Logger.Dispose();
            Logger = null;
        }

        Session.Dispose();
    }
}
