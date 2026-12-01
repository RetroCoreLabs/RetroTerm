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

        var window = new Views.AutoReplyWindow(stored?.Name ?? tab.Title, tab.Session.AutoReplies.GetRules(), scripts,
            stored != null, rules => SaveAutoRepliesAsync(tab, rules));
        LastAutoReplyWindowForTesting = window;
        window.Show(this);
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

        stored.AutoReplies = AutoReplyRule.CopyList(rules) ?? new List<AutoReplyRule>();
        try
        {
            await _configManager.UpdateAsync(stored);
        }
        catch (Exception ex)
        {
            return count + " in use on this tab, but saving to " + stored.Name + " failed: " + ex.Message;
        }

        return count + " in use on this tab and saved with " + stored.Name + ".";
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
