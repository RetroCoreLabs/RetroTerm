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
/// One rule as the grid shows it. Edits go straight into the rule and every column is told.
/// </summary>
public sealed class AutoReplyRow : INotifyPropertyChanged
{
    /// <summary>
    /// Creates a row for a rule.
    /// </summary>
    /// <param name="rule">
    /// The rule, edited in place.
    /// </param>
    /// <param name="number">
    /// Its place in the list, from 1.
    /// </param>
    public AutoReplyRow(AutoReplyRule rule, int number)
    {
        Rule = rule ?? throw new ArgumentNullException(nameof(rule));
        Number = number;
    }

    /// <inheritdoc/>
    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>
    /// The rule.
    /// </summary>
    public AutoReplyRule Rule { get; }

    /// <summary>
    /// Its place in the list, from 1 (rules are checked in this order).
    /// </summary>
    public int Number { get; private set; }

    /// <summary>
    /// The text looked for.
    /// </summary>
    public string Pattern => Rule.Pattern;

    /// <summary>
    /// The reply as written, and the script after an arrow when there is one.
    /// </summary>
    public string ReplyText => string.IsNullOrWhiteSpace(Rule.Script) ? Rule.Reply : Rule.Reply + "  + script " + Rule.Script;

    /// <summary>
    /// The badge's word.
    /// </summary>
    public string WhereText => !Rule.Enabled ? "Off" : Rule.Anywhere ? "Anywhere" : "Prompt";

    /// <summary>
    /// Whether the badge is the prompt one.
    /// </summary>
    public bool IsPrompt => Rule.Enabled && !Rule.Anywhere;

    /// <summary>
    /// Whether the badge is the anywhere one.
    /// </summary>
    public bool IsAnywhere => Rule.Enabled && Rule.Anywhere;

    /// <summary>
    /// Whether the rule is switched off.
    /// </summary>
    public bool IsOff => !Rule.Enabled;

    /// <summary>
    /// The case and once options in words.
    /// </summary>
    public string OptionsText
    {
        get
        {
            if (Rule.IgnoreCase && Rule.OncePerConnection) return "any case, once";
            if (Rule.IgnoreCase) return "any case";
            if (Rule.OncePerConnection) return "once per connection";
            return "every time";
        }
    }

    /// <summary>
    /// Sets the place in the list.
    /// </summary>
    /// <param name="number">
    /// From 1.
    /// </param>
    public void Renumber(int number)
    {
        Number = number;
        Changed(nameof(Number));
    }

    /// <summary>
    /// Tells the grid every column may have changed.
    /// </summary>
    public void Refresh()
    {
        Changed(nameof(Pattern));
        Changed(nameof(ReplyText));
        Changed(nameof(WhereText));
        Changed(nameof(IsPrompt));
        Changed(nameof(IsAnywhere));
        Changed(nameof(IsOff));
        Changed(nameof(OptionsText));
    }

    private void Changed(string name) => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(name));
}

/// <summary>
/// Connection, Automatic Replies: the tab's rules in a sortable grid, an editor for the chosen
/// rule, and Save, which puts them on the tab at once and saves them with the stored connection
/// (PLAN.md item 23, from ZOC).
/// </summary>
/// <remarks>
/// What a rule does and when it fires is decided in Core (AutoReplyWatcher). What Save does is
/// handed in, so the window holds no business logic and a test can watch it.
/// </remarks>
public partial class AutoReplyWindow : Window
{
    // The script dropdown's first entry.
    private const string NoScript = "(no script)";

    private readonly Func<List<AutoReplyRule>, Task<string>> _save;
    private readonly AvaloniaList<AutoReplyRow> _rows = new AvaloniaList<AutoReplyRow>();
    private readonly DataGrid _grid;
    private readonly TextBox _patternBox;
    private readonly TextBox _replyBox;
    private readonly ComboBox _scriptCombo;
    private readonly CheckBox _enabledBox;
    private readonly CheckBox _anywhereBox;
    private readonly CheckBox _ignoreCaseBox;
    private readonly CheckBox _onceBox;
    private readonly Border _editor;
    private readonly StackPanel _emptyState;
    private readonly TextBlock _status;
    private readonly TextBlock _count;
    private readonly Button _deleteButton;
    private readonly Button _upButton;
    private readonly Button _downButton;
    private bool _loadingEditor;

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

        _grid = this.FindControl<DataGrid>("RuleGrid")!;
        _patternBox = this.FindControl<TextBox>("PatternBox")!;
        _replyBox = this.FindControl<TextBox>("ReplyBox")!;
        _scriptCombo = this.FindControl<ComboBox>("ScriptCombo")!;
        _enabledBox = this.FindControl<CheckBox>("EnabledBox")!;
        _anywhereBox = this.FindControl<CheckBox>("AnywhereBox")!;
        _ignoreCaseBox = this.FindControl<CheckBox>("IgnoreCaseBox")!;
        _onceBox = this.FindControl<CheckBox>("OnceBox")!;
        _editor = this.FindControl<Border>("EditorPanel")!;
        _emptyState = this.FindControl<StackPanel>("EmptyState")!;
        _status = this.FindControl<TextBlock>("StatusText")!;
        _count = this.FindControl<TextBlock>("CountText")!;
        _deleteButton = this.FindControl<Button>("DeleteButton")!;
        _upButton = this.FindControl<Button>("UpButton")!;
        _downButton = this.FindControl<Button>("DownButton")!;

        this.FindControl<TextBlock>("SubtitleText")!.Text = isStored
            ? "For " + connectionName + ". Save puts them on the tab now and keeps them with the connection."
            : "For " + connectionName + ", this tab only: it is not a stored connection, so nothing is kept after it closes.";
        this.FindControl<TextBlock>("SaveText")!.Text = isStored ? "Save" : "Use on this tab";

        var scriptItems = new List<string>(scripts?.Count + 1 ?? 1) { NoScript };
        for (int i = 0; scripts != null && i < scripts.Count; i++) scriptItems.Add(scripts[i]);
        _scriptCombo.ItemsSource = scriptItems;

        List<AutoReplyRule> copy = AutoReplyRule.CopyList(rules) ?? new List<AutoReplyRule>();
        for (int i = 0; i < copy.Count; i++) _rows.Add(new AutoReplyRow(copy[i], i + 1));
        _grid.ItemsSource = new DataGridCollectionView(_rows);

        // Every second row shaded (DataGridRow.alt); rows are reused, so set on each load.
        _grid.LoadingRow += (_, e) => e.Row.Classes.Set("alt", e.Row.Index % 2 == 1);
        _grid.SelectionChanged += (_, _) => LoadEditor();

        // TextChanged does not fire on a programmatic Text set (CLAUDE.md, Avalonia); the property does.
        _patternBox.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) StoreEditor(); };
        _replyBox.PropertyChanged += (_, e) => { if (e.Property == TextBox.TextProperty) StoreEditor(); };
        _scriptCombo.SelectionChanged += (_, _) => StoreEditor();
        _enabledBox.IsCheckedChanged += (_, _) => StoreEditor();
        _anywhereBox.IsCheckedChanged += (_, _) => StoreEditor();
        _ignoreCaseBox.IsCheckedChanged += (_, _) => StoreEditor();
        _onceBox.IsCheckedChanged += (_, _) => StoreEditor();

        ApplyGridBrushes();
        ThemeManager.Instance.ThemeChanged += ApplyGridBrushes;
        Closed += (_, _) => ThemeManager.Instance.ThemeChanged -= ApplyGridBrushes;

        if (_rows.Count > 0) _grid.SelectedIndex = 0;
        LoadEditor();
    }

    /// <summary>
    /// The rules as the window holds them now, in order.
    /// </summary>
    public List<AutoReplyRule> CurrentRules()
    {
        var rules = new List<AutoReplyRule>(_rows.Count);
        for (int i = 0; i < _rows.Count; i++) rules.Add(_rows[i].Rule.Copy());
        return rules;
    }

    /// <summary>
    /// The status line's text (for tests).
    /// </summary>
    public string StatusTextForTesting => _status.Text ?? string.Empty;

    private AutoReplyRow? SelectedRow => _grid.SelectedItem as AutoReplyRow;

    private void LoadEditor()
    {
        AutoReplyRow? row = SelectedRow;
        _loadingEditor = true;
        try
        {
            _editor.IsEnabled = row != null;
            _patternBox.Text = row?.Rule.Pattern ?? string.Empty;
            _replyBox.Text = row?.Rule.Reply ?? string.Empty;
            string script = string.IsNullOrWhiteSpace(row?.Rule.Script) ? NoScript : row!.Rule.Script!;
            var items = (List<string>)_scriptCombo.ItemsSource!;
            if (!items.Contains(script)) items.Add(script);
            _scriptCombo.SelectedItem = script;
            _enabledBox.IsChecked = row?.Rule.Enabled ?? true;
            _anywhereBox.IsChecked = row?.Rule.Anywhere ?? false;
            _ignoreCaseBox.IsChecked = row?.Rule.IgnoreCase ?? false;
            _onceBox.IsChecked = row?.Rule.OncePerConnection ?? false;
        }
        finally
        {
            _loadingEditor = false;
        }

        UpdateButtons();
    }

    private void StoreEditor()
    {
        if (_loadingEditor) return;
        AutoReplyRow? row = SelectedRow;
        if (row == null) return;

        row.Rule.Pattern = _patternBox.Text ?? string.Empty;
        row.Rule.Reply = _replyBox.Text ?? string.Empty;
        string? script = _scriptCombo.SelectedItem as string;
        row.Rule.Script = script == null || script == NoScript ? null : script;
        row.Rule.Enabled = _enabledBox.IsChecked == true;
        row.Rule.Anywhere = _anywhereBox.IsChecked == true;
        row.Rule.IgnoreCase = _ignoreCaseBox.IsChecked == true;
        row.Rule.OncePerConnection = _onceBox.IsChecked == true;
        row.Refresh();
        _status.Text = "Not saved yet.";
    }

    private void UpdateButtons()
    {
        int index = SelectedRow == null ? -1 : _rows.IndexOf(SelectedRow);
        _deleteButton.IsEnabled = index >= 0;
        _upButton.IsEnabled = index > 0;
        _downButton.IsEnabled = index >= 0 && index < _rows.Count - 1;
        _emptyState.IsVisible = _rows.Count == 0;
        _count.Text = _rows.Count == 1 ? "1 rule" : _rows.Count.ToString(CultureInfo.InvariantCulture) + " rules";
    }

    private void Renumber()
    {
        for (int i = 0; i < _rows.Count; i++) _rows[i].Renumber(i + 1);
    }

    /// <summary>
    /// Adds a new rule at the end and chooses it, ready to type into.
    /// </summary>
    public void AddRule()
    {
        var row = new AutoReplyRow(new AutoReplyRule(), _rows.Count + 1);
        _rows.Add(row);
        _grid.SelectedItem = row;
        LoadEditor();
        _patternBox.Focus();
        _status.Text = "Type the text to look for and the reply.";
    }

    private void OnAddClick(object? sender, RoutedEventArgs e) => AddRule();

    private void OnDeleteClick(object? sender, RoutedEventArgs e)
    {
        AutoReplyRow? row = SelectedRow;
        if (row == null) return;
        int index = _rows.IndexOf(row);
        _rows.RemoveAt(index);
        Renumber();
        if (_rows.Count > 0) _grid.SelectedIndex = Math.Min(index, _rows.Count - 1);
        LoadEditor();
        _status.Text = "Rule deleted. Not saved yet.";
    }

    private void OnUpClick(object? sender, RoutedEventArgs e) => Move(-1);

    private void OnDownClick(object? sender, RoutedEventArgs e) => Move(1);

    private void Move(int step)
    {
        AutoReplyRow? row = SelectedRow;
        if (row == null) return;
        int index = _rows.IndexOf(row);
        int to = index + step;
        if (to < 0 || to >= _rows.Count) return;
        _rows.Move(index, to);
        Renumber();
        _grid.SelectedItem = row;
        UpdateButtons();
        _status.Text = "Order changed. Not saved yet.";
    }

    /// <summary>
    /// Save: refuses a rule with no text or nothing to do, by number; otherwise hands the rules
    /// to the save step and shows what it said.
    /// </summary>
    /// <returns>
    /// The save.
    /// </returns>
    public async Task SaveAsync()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            AutoReplyRule rule = _rows[i].Rule;
            if (rule.Pattern.Length == 0)
            {
                _status.Text = "Rule " + (i + 1).ToString(CultureInfo.InvariantCulture) + " has no text to look for.";
                _grid.SelectedIndex = i;
                return;
            }

            if (rule.Reply.Length == 0 && string.IsNullOrWhiteSpace(rule.Script))
            {
                _status.Text = "Rule " + (i + 1).ToString(CultureInfo.InvariantCulture) + " has no reply and no script.";
                _grid.SelectedIndex = i;
                return;
            }

            if (!Core.Scripting.ScriptStringEscapes.TryDecode(rule.Reply, out _, out string? error))
            {
                _status.Text = "Rule " + (i + 1).ToString(CultureInfo.InvariantCulture) + ": " + error;
                _grid.SelectedIndex = i;
                return;
            }
        }

        _status.Text = await _save(CurrentRules());
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e) => await SaveAsync();

    private void OnCloseClick(object? sender, RoutedEventArgs e) => Close();

    // The grid's own brushes, from the theme (as PrintedFilesWindow does).
    private void ApplyGridBrushes()
    {
        IBrush? selected = Brush("SelectedBackgroundBrush");
        IBrush? hover = Brush("HoverBackgroundBrush");
        IBrush? border = Brush("BorderBrush");
        if (selected != null)
        {
            Resources["DataGridRowSelectedBackgroundBrush"] = selected;
            Resources["DataGridRowSelectedUnfocusedBackgroundBrush"] = selected;
            Resources["DataGridRowSelectedHoveredBackgroundBrush"] = selected;
            Resources["DataGridRowSelectedHoveredUnfocusedBackgroundBrush"] = selected;
        }

        Resources["DataGridRowSelectedBackgroundOpacity"] = 1.0;
        Resources["DataGridRowSelectedUnfocusedBackgroundOpacity"] = 1.0;
        Resources["DataGridRowSelectedHoveredBackgroundOpacity"] = 1.0;
        Resources["DataGridRowSelectedHoveredUnfocusedBackgroundOpacity"] = 1.0;
        if (hover is ISolidColorBrush solidHover) Resources["DataGridRowHoveredBackgroundColor"] = solidHover.Color;
        if (border != null) Resources["DataGridGridLinesBrush"] = border;

        IBrush? header = Brush("PanelBackgroundBrush");
        if (header != null)
        {
            Resources["DataGridColumnHeaderBackgroundBrush"] = header;
            Resources["DataGridColumnHeaderHoveredBackgroundBrush"] = hover ?? header;
            Resources["DataGridColumnHeaderPressedBackgroundBrush"] = selected ?? header;
        }

        IBrush? secondary = Brush("SecondaryTextBrush");
        if (secondary != null) Resources["DataGridColumnHeaderForegroundBrush"] = secondary;
    }

    private IBrush? Brush(string key)
        => this.TryFindResource(key, ActualThemeVariant, out object? value) ? value as IBrush : null;
}
