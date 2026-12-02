//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

using Avalonia.Controls;

namespace RetroTerm.Desktop;

/// <summary>
/// One copy of each tool window (UI style guide section 15: Log, Protocol Monitor, Gateway Debug,
/// Gateway Statistics, Printed Files and Auto Replies could open several copies). Asking for a
/// tool window that is already open brings the open one to the front instead of making another.
/// </summary>
public partial class MainWindow
{
    // The open tool windows by name: "log", "protocol-monitor", "gateway-debug",
    // "gateway-statistics", "printed-files", and "auto-replies:<tab id>" (one per tab, because
    // each tab has its own rules).
    private readonly Dictionary<string, Window> _toolWindows = new Dictionary<string, Window>(StringComparer.Ordinal);

    /// <summary>
    /// Shows the tool window with this name: the open one if there is one, otherwise a new one
    /// made by <paramref name="make"/>.
    /// </summary>
    /// <param name="name">
    /// The tool window's name.
    /// </param>
    /// <param name="make">
    /// Makes the window when none is open.
    /// </param>
    /// <returns>
    /// The window now shown, or null when <paramref name="make"/> gave none.
    /// </returns>
    internal Window? ShowToolWindow(string name, Func<Window?> make)
    {
        if (_toolWindows.TryGetValue(name, out Window? open))
        {
            if (open.WindowState == WindowState.Minimized)
                open.WindowState = WindowState.Normal;
            open.Activate();
            return open;
        }

        Window? window = make();
        if (window == null)
            return null;

        _toolWindows[name] = window;
        window.Closed += (_, _) =>
        {
            // Only forget it if it is still the one kept under this name.
            if (_toolWindows.TryGetValue(name, out Window? kept) && ReferenceEquals(kept, window))
                _toolWindows.Remove(name);
        };
        window.Show(this);
        return window;
    }

    /// <summary>
    /// The names of the tool windows open now, in no particular order.
    /// </summary>
    /// <returns>
    /// A new list of names.
    /// </returns>
    internal List<string> OpenToolWindowNames()
    {
        var names = new List<string>(_toolWindows.Count);
        names.AddRange(_toolWindows.Keys);
        return names;
    }
}
