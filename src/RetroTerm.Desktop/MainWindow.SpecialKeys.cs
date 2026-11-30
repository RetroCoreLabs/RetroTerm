//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Models;

namespace RetroTerm.Desktop;

/// <summary>
/// The special-keys bar between the tab strip and the screen (Ronny, 30 November 2026).
/// </summary>
/// <remarks>
/// <para>
/// One bar for the window, following the tab in front: it shows that tab's terminal keys
/// (ISpecialKeysTerminal) when that tab's ShowSpecialKeys is on. A click runs the SENDKEY command
/// through the window's command registry, the same registry scripts and MCP use, so a button is
/// exactly SENDKEY with the button's key name.
/// </para>
/// </remarks>
public partial class MainWindow
{
    private SpecialKeysBar? _specialKeysBar;

    // The emulator the bar's buttons were built for, so a refresh that changes nothing does not
    // rebuild every button.
    private object? _specialKeysBuiltFor;

    /// <summary>
    /// Gets the special-keys bar, for the tests.
    /// </summary>
    internal SpecialKeysBar? SpecialKeysBarForTesting => _specialKeysBar;

    /// <summary>
    /// Gets the task of the last key the bar pressed, for the tests to wait on.
    /// </summary>
    internal Task LastSpecialKeyPressForTesting { get; private set; } = Task.CompletedTask;

    /// <summary>
    /// Finds the bar in the layout and hooks its clicks. Called once, the first time the bar is
    /// refreshed.
    /// </summary>
    private void FindSpecialKeysBar()
    {
        if (_specialKeysBar != null)
        {
            return;
        }

        _specialKeysBar = this.FindControl<SpecialKeysBar>("SpecialKeysBar");
        if (_specialKeysBar != null)
        {
            _specialKeysBar.KeyPressed += name => LastSpecialKeyPressForTesting = PressSpecialKeyAsync(name);
        }
    }

    /// <summary>
    /// Makes the bar match the tab in front: its terminal's keys, shown when that tab wants the
    /// bar and its terminal has keys to show; and the View menu tick to match.
    /// </summary>
    private void RefreshSpecialKeysBar()
    {
        FindSpecialKeysBar();
        if (_specialKeysBar == null)
        {
            return;
        }

        var tab = _activeTab;
        object? emulator = tab?.Session.Emulator;
        if (!ReferenceEquals(emulator, _specialKeysBuiltFor))
        {
            _specialKeysBar.ShowKeysOf(emulator);
            _specialKeysBuiltFor = emulator;
        }

        // The Break key works only where the connection can carry a break (telnet).
        _specialKeysBar.SetBreakAvailable(tab != null && tab.Session.CanSendBreak);

        bool wanted = tab != null && tab.ShowSpecialKeys;
        _specialKeysBar.IsVisible = wanted && _specialKeysBar.Keys.Count > 0;

        var item = this.FindControl<MenuItem>("SpecialKeysMenuItem");
        if (item != null)
        {
            item.IsChecked = wanted;
            item.IsEnabled = tab != null && _specialKeysBar.Keys.Count > 0;
        }
    }

    /// <summary>
    /// Hooks a new tab so the bar follows its ShowSpecialKeys while it is in front.
    /// </summary>
    /// <param name="tab">
    /// The new tab.
    /// </param>
    private void WatchSpecialKeys(TabSession tab)
    {
        tab.ShowSpecialKeysChanged += () =>
        {
            if (ReferenceEquals(tab, _activeTab))
            {
                RefreshSpecialKeysBar();
            }
        };

        // A connect or reconnect can change the connection (and so whether Break works) and the
        // terminal (and so the keys). Raised off the UI thread, so the refresh is posted there.
        tab.Session.StatusChanged += _ => Avalonia.Threading.Dispatcher.UIThread.Post(() =>
        {
            if (ReferenceEquals(tab, _activeTab))
            {
                RefreshSpecialKeysBar();
            }
        });
    }

    /// <summary>
    /// View, Special Keys Bar: shows or hides the bar for the tab in front. A live switch only:
    /// nothing is saved, so every new tab starts with the bar off.
    /// </summary>
    /// <param name="sender">
    /// The menu item.
    /// </param>
    /// <param name="e">
    /// Click details, unused.
    /// </param>
    private void OnSpecialKeysClick(object? sender, RoutedEventArgs e)
    {
        if (_activeTab != null)
        {
            _activeTab.ShowSpecialKeys = !_activeTab.ShowSpecialKeys;
        }
    }

    /// <summary>
    /// Presses one key from the bar through SENDKEY, tells the status bar when it was refused,
    /// and gives the keyboard back to the terminal.
    /// </summary>
    /// <param name="keyName">
    /// The full key name (IBM.PA1).
    /// </param>
    /// <returns>
    /// A task that completes when the key has been pressed.
    /// </returns>
    private async Task PressSpecialKeyAsync(string keyName)
    {
        var tab = _activeTab;
        if (tab == null)
        {
            return;
        }

        try
        {
            var args = new Core.Commands.CommandArgs();
            args.Set("key", keyName);
            var result = await GetOrCreateCommandRegistry()
                .ExecuteAsync("SENDKEY", tab.Session, args)
                .ConfigureAwait(true);
            if (!result.Success)
            {
                UpdateStatus("Not sent: " + result.Error);
            }
        }
        catch (Exception ex)
        {
            UpdateStatus("Not sent: " + keyName + ": " + ex.Message);
        }

        // The buttons cannot take focus, but a click can still land focus on the window; typing
        // must go on into the terminal.
        tab.Control.Focus();
    }
}
