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
/// The automatic-reply rules in a sortable, themed grid with an editor for the chosen rule, as ONE
/// control used by the Connection, Automatic Replies window (a live tab) and by the Automatic
/// Replies tab of Manage Connections (a stored connection, before connecting).
/// </summary>
/// <remarks>
/// It only edits a list. What a rule does is decided in Core (AutoReplyWatcher); what happens to the
/// list is up to the owner, which reads <see cref="CurrentRules"/> and listens to
/// <see cref="RulesChanged"/>. Split out of AutoReplyWindow on 1 December 2026 so the two places
/// share one grid and one editor rather than two copies of them.
/// </remarks>
public partial class AutoReplyEditor : UserControl
{
    // The script dropdown's first entry.
    private const string NoScript = "(no script)";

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
    private readonly TextBlock _count;
    private readonly Button _deleteButton;
    private readonly Button _upButton;
    private readonly Button _downButton;
    private bool _loadingEditor;

    /// <summary>
    /// Builds an empty editor; <see cref="Load"/> gives it its rules.
    /// </summary>
    public AutoReplyEditor()
    {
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
        _count = this.FindControl<TextBlock>("CountText")!;
        _deleteButton = this.FindControl<Button>("DeleteButton")!;
        _upButton = this.FindControl<Button>("UpButton")!;
        _downButton = this.FindControl<Button>("DownButton")!;

        _scriptCombo.ItemsSource = new List<string> { NoScript };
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

        // The grid's own brushes follow the theme while the control is on screen.
        AttachedToVisualTree += (_, _) =>
        {
            ApplyGridBrushes();
            ThemeManager.Instance.ThemeChanged += ApplyGridBrushes;
        };
        DetachedFromVisualTree += (_, _) => ThemeManager.Instance.ThemeChanged -= ApplyGridBrushes;

        LoadEditor();
    }

    /// <summary>
    /// Raised when the user changes the rules (an edit, an add, a delete or a move), with a short
    /// sentence for the owner's status line. Not raised by <see cref="Load"/>.
    /// </summary>
    public event Action<string>? RulesChanged;

    /// <summary>
    /// Shows a list of rules; copied, so nothing outside changes until the owner reads
    /// <see cref="CurrentRules"/>.
    /// </summary>
    /// <param name="rules">
    /// The rules.
    /// </param>
    /// <param name="scripts">
    /// The script library's names, for the script dropdown.
    /// </param>
    public void Load(IReadOnlyList<AutoReplyRule> rules, IReadOnlyList<string> scripts)
    {
        var scriptItems = new List<string>((scripts?.Count ?? 0) + 1) { NoScript };
        for (int i = 0; scripts != null && i < scripts.Count; i++) scriptItems.Add(scripts[i]);
        _loadingEditor = true;
        try
        {
            _scriptCombo.ItemsSource = scriptItems;
            _rows.Clear();
            List<AutoReplyRule> copy = AutoReplyRule.CopyList(rules) ?? new List<AutoReplyRule>();
            for (int i = 0; i < copy.Count; i++) _rows.Add(new AutoReplyRow(copy[i], i + 1));
        }
        finally
        {
            _loadingEditor = false;
        }

        if (_rows.Count > 0) _grid.SelectedIndex = 0;
        LoadEditor();
    }

    /// <summary>
    /// The rules as the editor holds them now, in order (copies).
    /// </summary>
    /// <returns>
    /// The rules.
    /// </returns>
    public List<AutoReplyRule> CurrentRules()
    {
        var rules = new List<AutoReplyRule>(_rows.Count);
        for (int i = 0; i < _rows.Count; i++) rules.Add(_rows[i].Rule.Copy());
        return rules;
    }

    /// <summary>
    /// Checks every rule: text to look for, something to do, a reply whose escapes decode. The
    /// first bad rule is chosen in the grid.
    /// </summary>
    /// <returns>
    /// Null when all are good, else the sentence naming the bad rule by number.
    /// </returns>
    public string? Validate()
    {
        for (int i = 0; i < _rows.Count; i++)
        {
            AutoReplyRule rule = _rows[i].Rule;
            string number = "Rule " + (i + 1).ToString(CultureInfo.InvariantCulture);
            string? problem = null;
            if (rule.Pattern.Length == 0)
            {
                problem = number + " has no text to look for.";
            }
            else if (rule.Reply.Length == 0 && string.IsNullOrWhiteSpace(rule.Script))
            {
                problem = number + " has no reply and no script.";
            }
            else if (!Core.Scripting.ScriptStringEscapes.TryDecode(rule.Reply, out _, out string? error))
            {
                problem = number + ": " + error;
            }

            if (problem != null)
            {
                _grid.SelectedIndex = i;
                return problem;
            }
        }

        return null;
    }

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
        RulesChanged?.Invoke("Not saved yet.");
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
        RulesChanged?.Invoke("Type the text to look for and the reply.");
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
        RulesChanged?.Invoke("Rule deleted. Not saved yet.");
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
        RulesChanged?.Invoke("Order changed. Not saved yet.");
    }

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
