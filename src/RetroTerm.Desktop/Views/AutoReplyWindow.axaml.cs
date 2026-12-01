//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.Media;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop.Themes;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// Connection, Automatic Replies: the tab's rules in the shared rule grid and editor
/// (<see cref="AutoReplyEditor"/>), and Save, which puts them on the tab at once and saves them with
/// the stored connection (PLAN.md item 23, from ZOC).
/// </summary>
/// <remarks>
/// What a rule does and when it fires is decided in Core (AutoReplyWatcher). What Save does is
/// handed in, so the window holds no business logic and a test can watch it.
/// </remarks>
public partial class AutoReplyWindow : Window
{
    private readonly Func<List<AutoReplyRule>, Task<string>> _save;
    private readonly AutoReplyEditor _editor;
    private readonly TextBlock _status;

    /// <summary>
    /// For the XAML loader only.
    /// </summary>
    public AutoReplyWindow()
        : this("this tab", Array.Empty<AutoReplyRule>(), Array.Empty<string>(), true, _ => Task.FromResult("saved"))
    {
    }

    /// <summary>
    /// Builds the window.
    /// </summary>
    /// <param name="connectionName">
    /// The tab's connection, for the subtitle.
    /// </param>
    /// <param name="rules">
    /// The rules now; copied, so nothing changes until Save.
    /// </param>
    /// <param name="scripts">
    /// The script library's names, for the script dropdown.
    /// </param>
    /// <param name="isStored">
    /// Whether the connection is a stored one, so Save also saves (otherwise the rules are for this
    /// tab only, and the subtitle and button say so).
    /// </param>
    /// <param name="save">
    /// Puts the rules on the tab (and the stored connection), and returns what happened in words.
    /// </param>
    public AutoReplyWindow(string connectionName, IReadOnlyList<AutoReplyRule> rules, IReadOnlyList<string> scripts,
        bool isStored, Func<List<AutoReplyRule>, Task<string>> save)
    {
        _save = save ?? throw new ArgumentNullException(nameof(save));
        AvaloniaXamlLoader.Load(this);

        _editor = this.FindControl<AutoReplyEditor>("RuleEditor")!;
        _status = this.FindControl<TextBlock>("StatusText")!;

        this.FindControl<TextBlock>("SubtitleText")!.Text = isStored
            ? "For " + connectionName + ". Save puts them on the tab now and keeps them with the connection."
            : "For " + connectionName + ", this tab only: it is not a stored connection, so nothing is kept after it closes.";
        this.FindControl<TextBlock>("SaveText")!.Text = isStored ? "Save" : "Use on this tab";

        _editor.Load(rules, scripts);
        _editor.RulesChanged += text => _status.Text = text;
    }

    /// <summary>
    /// The shared rule grid and editor (for tests).
    /// </summary>
    public AutoReplyEditor Editor => _editor;

    /// <summary>
    /// The rules as the window holds them now, in order.
    /// </summary>
    /// <returns>
    /// The rules.
    /// </returns>
    public List<AutoReplyRule> CurrentRules() => _editor.CurrentRules();

    /// <summary>
    /// The status line's text (for tests).
    /// </summary>
    public string StatusTextForTesting => _status.Text ?? string.Empty;

    /// <summary>
    /// Adds a new rule at the end and chooses it, ready to type into.
    /// </summary>
    public void AddRule() => _editor.AddRule();

    /// <summary>
    /// Save: refuses a rule with no text or nothing to do, by number; otherwise hands the rules
    /// to the save step and shows what it said.
    /// </summary>
    /// <returns>
    /// The save.
    /// </returns>
    public async Task SaveAsync()
    {
        string? problem = _editor.Validate();
        if (problem != null)
        {
            _status.Text = problem;
            return;
        }

        _status.Text = await _save(CurrentRules());
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e) => await SaveAsync();

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();
}
