//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Avalonia.Interactivity;
using Avalonia.Threading;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Logging;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop.Models;

namespace RetroTerm.Desktop;

/// <summary>
/// The three ZOC features (PLAN.md item 23): View, All Tabs (live pictures and typing into every
/// tab) and Connection, Automatic Replies. The work itself is in Core (BroadcastInput,
/// AutoReplyWatcher); this file opens the windows and connects them to the tabs.
/// </summary>
public partial class MainWindow
{
    /// <summary>
    /// The last All Tabs window opened (for tests).
    /// </summary>
    internal Views.AllTabsWindow? LastAllTabsWindowForTesting { get; private set; }

    /// <summary>
    /// The last Automatic Replies window opened (for tests).
    /// </summary>
    internal Views.AutoReplyWindow? LastAutoReplyWindowForTesting { get; private set; }

    /// <summary>
    /// View, All Tabs and Connection, Type to All Tabs: one window for both.
    /// </summary>
    private void OnAllTabsClick(object? sender, RoutedEventArgs e)
    {
        var tabs = new List<TabSession>(_tabs.Count);
        for (int i = 0; i < _tabs.Count; i++) tabs.Add(_tabs[i]);
        var window = new Views.AllTabsWindow(tabs, _activeTab, SelectTab);
        LastAllTabsWindowForTesting = window;
        window.Show(this);
    }

    /// <summary>
    /// Connection, Automatic Replies, for the tab in front.
    /// </summary>
    private void OnAutoRepliesClick(object? sender, RoutedEventArgs e)
    {
        TabSession? tab = _activeTab;
        if (tab == null)
        {
            UpdateStatus("Open a tab first: automatic replies belong to a tab's connection.");
            return;
        }

        HostConfiguration? stored = FindStoredConnection(tab);
        IReadOnlyList<string> scripts;
        try
        {
            scripts = GetOrCreateScriptLibrary().List();
        }
        catch (Exception ex)
        {
            // An unreadable scripts folder leaves the dropdown empty and says why; the rules work.
            ApplicationLogger.Log(LogCategory.Session, LogLevel.Warn, "MainWindow", "Script library not readable: " + ex.Message);
            scripts = Array.Empty<string>();
        }

        // One Auto Replies window per tab (each tab has its own rules): a second click brings the
        // open one to the front.
        ShowToolWindow("auto-replies:" + tab.Id.ToString("N"), () =>
        {
            var window = new Views.AutoReplyWindow(stored?.Name ?? tab.Title, tab.Session.AutoReplies.GetRules(), scripts,
                stored != null, rules => SaveAutoRepliesAsync(tab, rules));
            LastAutoReplyWindowForTesting = window;
            return window;
        });
    }

    /// <summary>
    /// Puts rules on a tab now, and saves them with its stored connection when it has one.
    /// </summary>
    /// <param name="tab">
    /// The tab.
    /// </param>
    /// <param name="rules">
    /// The rules.
    /// </param>
    /// <returns>
    /// What happened, in words, for the window's status line.
    /// </returns>
    internal async Task<string> SaveAutoRepliesAsync(TabSession tab, List<AutoReplyRule> rules)
    {
        await tab.Session.SetAutoRepliesAsync(rules);

        // The tab's parameters carry them too, so a Reconnect keeps them. Set on the object, not by
        // assigning LastConnectionParameters, which would apply every other setting again.
        if (tab.LastConnectionParameters != null)
        {
            tab.LastConnectionParameters.AutoReplies = rules.Count == 0 ? null : AutoReplyRule.CopyList(rules);
        }

        HostConfiguration? stored = FindStoredConnection(tab);
        string count = rules.Count == 1 ? "1 rule" : rules.Count + " rules";
        if (stored == null)
        {
            return count + " in use on this tab (not a stored connection, so not saved).";
        }

        string? problem = await StoreAutoRepliesAsync(stored, rules);
        if (problem != null)
        {
            return count + " in use on this tab, but saving to " + stored.Name + " failed: " + problem;
        }

        return count + " in use on this tab and saved with " + stored.Name + ".";
    }

    /// <summary>
    /// Writes rules into a stored connection and saves the connection list.
    /// </summary>
    /// <param name="stored">
    /// The stored connection.
    /// </param>
    /// <param name="rules">
    /// The rules.
    /// </param>
    /// <returns>
    /// Null when saved, else why not.
    /// </returns>
    private async Task<string?> StoreAutoRepliesAsync(HostConfiguration stored, List<AutoReplyRule> rules)
    {
        stored.AutoReplies = AutoReplyRule.CopyList(rules) ?? new List<AutoReplyRule>();
        try
        {
            await _configManager.UpdateAsync(stored);
        }
        catch (Exception ex)
        {
            return ex.Message;
        }

        return null;
    }

    /// <summary>
    /// The tab (in this window or popped out) that owns a session. Runs on the UI thread.
    /// </summary>
    /// <param name="session">
    /// The session.
    /// </param>
    /// <returns>
    /// The tab, or null.
    /// </returns>
    private TabSession? FindAnyTabForSession(Core.Session.TerminalSession session)
    {
        TabSession? tab = FindTabForSession(session);
        for (int i = 0; tab == null && i < _popoutWindows.Count; i++)
        {
            if (ReferenceEquals(_popoutWindows[i].TabSession.Session, session)) tab = _popoutWindows[i].TabSession;
        }

        return tab;
    }

    /// <summary>
    /// For AUTOREPLY save=true: the stored connection a session's tab was opened from. Safe from
    /// any thread.
    /// </summary>
    /// <param name="session">
    /// The tab's session.
    /// </param>
    /// <returns>
    /// The stored connection's name, or null for none.
    /// </returns>
    internal string? StoredConnectionNameOf(Core.Session.TerminalSession session)
    {
        return Dispatcher.UIThread.Invoke(() =>
        {
            TabSession? tab = FindAnyTabForSession(session);
            return tab == null ? null : FindStoredConnection(tab)?.Name;
        });
    }

    /// <summary>
    /// For AUTOREPLY save=true: saves the rules now on a session with its tab's stored connection,
    /// and keeps them on the tab's parameters so a Reconnect has them. Safe from any thread.
    /// </summary>
    /// <param name="session">
    /// The tab's session.
    /// </param>
    /// <param name="rules">
    /// The rules, already in use on the tab.
    /// </param>
    /// <returns>
    /// Null when saved, else why not.
    /// </returns>
    internal Task<string?> SaveAutoRepliesForSessionAsync(Core.Session.TerminalSession session, List<AutoReplyRule> rules)
    {
        return Dispatcher.UIThread.InvokeAsync(async () =>
        {
            TabSession? tab = FindAnyTabForSession(session);
            HostConfiguration? stored = tab == null ? null : FindStoredConnection(tab);
            if (tab == null || stored == null) return "the tab has no stored connection";
            if (tab.LastConnectionParameters != null)
            {
                tab.LastConnectionParameters.AutoReplies = rules.Count == 0 ? null : AutoReplyRule.CopyList(rules);
            }

            return await StoreAutoRepliesAsync(stored, rules);
        });
    }

    /// <summary>
    /// The stored connection a tab was opened from, found by the name its parameters carry.
    /// </summary>
    /// <param name="tab">
    /// The tab.
    /// </param>
    /// <returns>
    /// The stored connection, or null for a quick connect or one since deleted.
    /// </returns>
    private HostConfiguration? FindStoredConnection(TabSession tab)
    {
        string? name = tab.LastConnectionParameters?.ConnectionName;
        if (string.IsNullOrWhiteSpace(name)) return null;
        IReadOnlyList<HostConfiguration> saved = _configManager.Configurations;
        for (int i = 0; i < saved.Count; i++)
        {
            if (string.Equals(saved[i].Name, name, StringComparison.Ordinal)) return saved[i];
        }

        return null;
    }

    /// <summary>
    /// An automatic reply fired in a tab: runs its script (only this window has the script
    /// library) and says what happened on the status bar. Raised off the UI thread.
    /// </summary>
    /// <param name="tab">
    /// The tab.
    /// </param>
    /// <param name="rule">
    /// The rule.
    /// </param>
    /// <param name="problem">
    /// Null when its reply was typed, else why not.
    /// </param>
    private void OnTabAutoReplyFired(TabSession tab, AutoReplyRule rule, string? problem)
    {
        if (!string.IsNullOrWhiteSpace(rule.Script))
        {
            _ = RunHookScriptAsync(tab, rule.Script!.Trim(), "automatic reply");
        }

        string message = problem == null
            ? "Automatic reply to \"" + rule.Pattern + "\""
            : "Automatic reply to \"" + rule.Pattern + "\" not typed: " + problem;
        Dispatcher.UIThread.Post(() =>
        {
            if (tab == _activeTab) UpdateStatus(message);
        });
    }
}
