//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Views;

namespace RetroTerm.Desktop;

/// <summary>
/// The Tektronix windows of XTERM tabs (BUGS.md B74): one per tab, opened when the tab enters
/// Tektronix mode, closed with the tab.
/// </summary>
public partial class MainWindow
{
    private readonly Dictionary<TabSession, TektronixWindow> _tektronixWindows = new();

    /// <summary>
    /// The Tektronix window of a tab, or null when it has none open.
    /// </summary>
    /// <param name="tab">
    /// The tab.
    /// </param>
    /// <returns>
    /// The window, or null.
    /// </returns>
    internal TektronixWindow? TektronixWindowOf(TabSession tab)
        => _tektronixWindows.TryGetValue(tab, out var window) ? window : null;

    /// <summary>
    /// Shows the tab's Tektronix window, opening it the first time.
    /// </summary>
    /// <param name="tab">
    /// The XTERM tab that entered Tektronix mode.
    /// </param>
    /// <returns>
    /// The window.
    /// </returns>
    internal TektronixWindow ShowTektronixWindow(TabSession tab)
    {
        if (_tektronixWindows.TryGetValue(tab, out var open))
        {
            open.Activate();
            return open;
        }

        var window = new TektronixWindow(tab);
        window.InputReceived += input => OnTabInput(tab, input);
        window.Closed += (_, _) => _tektronixWindows.Remove(tab);
        tab.Disposed += () => Avalonia.Threading.Dispatcher.UIThread.Post(window.Close);
        _tektronixWindows[tab] = window;
        window.Show();
        return window;
    }
}
