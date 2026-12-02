//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using Avalonia.Media;
using Avalonia.Threading;
using RetroTerm.Core.Session;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Models;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// View, All Tabs: a small live picture of every open tab, and a line to type into all of them at
/// once (PLAN.md item 23, both from ZOC). Click a picture to go to that tab.
/// </summary>
/// <remarks>
/// <para>
/// The pictures are drawn by the real terminal renderer (<see cref="TabThumbnail"/>), and each is
/// redrawn only when its tab got new screen data (not on a timer). A card's Connected/Offline badge
/// follows the session's StatusChanged. The typing is done in Core (BroadcastInput, the same
/// code SENDALL runs), into each ticked tab that is connected; each card then says whether its tab
/// took the text, so one refusing tab (a locked 3270 keyboard) is plain to see.
/// </para>
/// <para>
/// Every colour is a theme brush (WindowBackgroundBrush, SectionBackgroundBrush, AccentBrush,
/// SuccessBrush, ErrorBrush ...), bound as dynamic resources so a theme change shows at once.
/// </para>
/// </remarks>
public sealed class AllTabsWindow : Window
{
    private readonly IReadOnlyList<TabSession> _tabs;
    private readonly Action<TabSession> _selectTab;
    private readonly List<Card> _cards = new List<Card>();
    private readonly TextBox _input;
    private readonly CheckBox _returnBox;
    private readonly Button _sendButton;
    private readonly TextBlock _status;

    /// <summary>
    /// Builds the window.
    /// </summary>
    /// <param name="tabs">
    /// The open tabs, in tab order.
    /// </param>
    /// <param name="activeTab">
    /// The tab chosen now, drawn with an accent border; may be null.
    /// </param>
    /// <param name="selectTab">
    /// Goes to a tab (called when a picture is clicked; the window then closes).
    /// </param>
    public AllTabsWindow(IReadOnlyList<TabSession> tabs, TabSession? activeTab, Action<TabSession> selectTab)
    {
        _tabs = tabs ?? throw new ArgumentNullException(nameof(tabs));
        _selectTab = selectTab ?? throw new ArgumentNullException(nameof(selectTab));

        Title = "All Tabs";
        Width = 1060;
        Height = 720;
        MinWidth = 560;
        MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        this[!BackgroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");

        var root = new DockPanel();

        // ── Header ──
        var header = new Border { Padding = new Thickness(20, 14), BorderThickness = new Thickness(0, 0, 0, 1) };
        header[!Border.BackgroundProperty] = new DynamicResourceExtension("PanelBackgroundBrush");
        header[!Border.BorderBrushProperty] = new DynamicResourceExtension("BorderBrush");
        var headerText = new StackPanel { Spacing = 3 };
        headerText.Children.Add(Themed(new TextBlock { Text = "All Tabs", FontSize = 18, FontWeight = FontWeight.SemiBold }, "PrimaryTextBrush"));
        headerText.Children.Add(Themed(new TextBlock
        {
            Name = "SubtitleText",
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            Text = tabs.Count == 1 ? "1 tab open. Click a picture to go to it." : tabs.Count.ToString(CultureInfo.InvariantCulture) + " tabs open. Click a picture to go to it.",
        }, "SecondaryTextBrush"));
        header.Child = headerText;
        DockPanel.SetDock(header, global::Avalonia.Controls.Dock.Top);
        root.Children.Add(header);

        // ── Footer: the line typed into every ticked tab ──
        var footer = new Border { Padding = new Thickness(20, 12), Classes = { "dialog-footer" } };
        var footerGrid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto,Auto"), RowDefinitions = new RowDefinitions("Auto,Auto") };
        _input = new TextBox { Name = "TypeAllBox", PlaceholderText = "Text to type into every ticked tab", VerticalContentAlignment = VerticalAlignment.Center };
        _input.KeyDown += OnInputKeyDown;
        _input.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty) UpdateSendButton();
        };
        footerGrid.Children.Add(_input);
        _returnBox = Themed(new CheckBox { Name = "ReturnBox", Content = "Return at the end", IsChecked = true, Margin = new Thickness(12, 0, 0, 0) }, "PrimaryTextBrush");
        Grid.SetColumn(_returnBox, 1);
        footerGrid.Children.Add(_returnBox);
        _sendButton = new Button { Name = "SendButton", Classes = { "Primary" }, Margin = new Thickness(12, 0, 8, 0) };
        _sendButton.Click += async (_, _) => await SendAsync();
        Grid.SetColumn(_sendButton, 2);
        footerGrid.Children.Add(_sendButton);
        var close = new Button { Name = "CloseButton", Content = "Close", Classes = { "Secondary" } };
        close.Click += (_, _) => Close();
        Grid.SetColumn(close, 3);
        footerGrid.Children.Add(close);
        _status = Themed(new TextBlock { Name = "StatusText", FontSize = 12, Margin = new Thickness(2, 8, 0, 0), TextTrimming = TextTrimming.CharacterEllipsis }, "SecondaryTextBrush");
        Grid.SetRow(_status, 1);
        Grid.SetColumnSpan(_status, 4);
        footerGrid.Children.Add(_status);
        footer.Child = footerGrid;
        DockPanel.SetDock(footer, global::Avalonia.Controls.Dock.Bottom);
        root.Children.Add(footer);

        // ── The pictures ──
        var wrap = new WrapPanel { Name = "CardPanel", Margin = new Thickness(14) };
        for (int i = 0; i < tabs.Count; i++)
        {
            var card = new Card(tabs[i], ReferenceEquals(tabs[i], activeTab), this);
            _cards.Add(card);
            wrap.Children.Add(card.View);
        }

        if (tabs.Count == 0)
        {
            var empty = new StackPanel { Name = "EmptyState", Spacing = 8, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            empty.Children.Add(Themed(new TextBlock { Text = "No tabs are open", FontSize = 15, FontWeight = FontWeight.SemiBold, HorizontalAlignment = HorizontalAlignment.Center }, "PrimaryTextBrush"));
            empty.Children.Add(Themed(new TextBlock { Text = "Open a connection with File, New Tab or Connection, Quick Connect.", FontSize = 12, HorizontalAlignment = HorizontalAlignment.Center }, "SecondaryTextBrush"));
            root.Children.Add(empty);
        }
        else
        {
            root.Children.Add(new ScrollViewer { Content = wrap });
        }

        Content = root;
        UpdateSendButton();

        // Live without a timer: each picture redraws itself when its tab's screen changes
        // (TabThumbnail), and each badge follows its session's connection state.
        Opened += (_, _) => _input.Focus();
        Closed += (_, _) =>
        {
            for (int i = 0; i < _cards.Count; i++) _cards[i].Detach();
        };
    }

    /// <summary>
    /// The cards, in tab order (for tests).
    /// </summary>
    internal IReadOnlyList<Card> Cards => _cards;

    /// <summary>
    /// The status line (for tests).
    /// </summary>
    internal string StatusTextForTesting => _status.Text ?? string.Empty;

    /// <summary>
    /// Puts the text in the typing line (for tests; a person types it).
    /// </summary>
    /// <param name="text">
    /// The text.
    /// </param>
    internal void SetInputForTesting(string text) => _input.Text = text;

    /// <summary>
    /// Brings the cards' connected badges and the Send button up to date. Runs on the UI thread.
    /// </summary>
    internal void RefreshBadges()
    {
        for (int i = 0; i < _cards.Count; i++) _cards[i].Refresh();
        UpdateSendButton();
    }

    /// <summary>
    /// Types the line into every ticked, connected tab, and shows each tab's outcome on its card.
    /// </summary>
    /// <returns>
    /// The typing.
    /// </returns>
    internal async Task SendAsync()
    {
        string text = _input.Text ?? string.Empty;
        if (_returnBox.IsChecked == true) text += "\r";
        if (text.Length == 0) return;

        var sessions = new List<TerminalSession>();
        var cards = new List<Card>();
        for (int i = 0; i < _cards.Count; i++)
        {
            if (!_cards[i].Included) continue;
            sessions.Add(_cards[i].Tab.Session);
            cards.Add(_cards[i]);
        }

        if (sessions.Count == 0)
        {
            _status.Text = "No tab is ticked.";
            return;
        }

        _sendButton.IsEnabled = false;
        BroadcastInput.Outcome[] outcomes = await BroadcastInput.SendToAllAsync(sessions, text);
        for (int i = 0; i < outcomes.Length; i++) cards[i].ShowOutcome(outcomes[i].Problem);
        BroadcastInput.Describe(outcomes, out int typed);
        _status.Text = "Typed into " + typed.ToString(CultureInfo.InvariantCulture) + " of " + outcomes.Length.ToString(CultureInfo.InvariantCulture)
            + (outcomes.Length == 1 ? " ticked tab." : " ticked tabs.") + (typed < outcomes.Length ? " The cards say why the others did not take it." : string.Empty);
        _input.Text = string.Empty;
        UpdateSendButton();
    }

    private async void OnInputKeyDown(object? sender, KeyEventArgs e)
    {
        if (e.Key != Key.Enter) return;
        e.Handled = true;
        await SendAsync();
    }

    private void UpdateSendButton()
    {
        int ticked = 0;
        for (int i = 0; i < _cards.Count; i++)
        {
            if (_cards[i].Included && _cards[i].Tab.IsConnected) ticked++;
        }

        _sendButton.Content = ticked == 1 ? "Type into 1 tab" : "Type into " + ticked.ToString(CultureInfo.InvariantCulture) + " tabs";
        _sendButton.IsEnabled = ticked > 0 && ((_input.Text?.Length ?? 0) > 0 || _returnBox.IsChecked == true);
    }

    private void Choose(TabSession tab)
    {
        _selectTab(tab);
        Close();
    }

    private static T Themed<T>(T control, string brush)
        where T : Control
    {
        if (control is TextBlock text) text[!TextBlock.ForegroundProperty] = new DynamicResourceExtension(brush);
        else if (control is TemplatedControl templated) templated[!TemplatedControl.ForegroundProperty] = new DynamicResourceExtension(brush);
        return control;
    }

    /// <summary>
    /// One tab's card: its name, a connected badge, the picture, the tick box and the last outcome.
    /// </summary>
    internal sealed class Card
    {
        private readonly AllTabsWindow _owner;
        private readonly Border _badge;
        private readonly TextBlock _badgeText;
        private readonly TextBlock _outcome;
        private readonly CheckBox _include;
        private readonly Action<Core.Protocols.ConnectionStatus> _onStatus;
        private bool? _shownConnected;

        public Card(TabSession tab, bool isActive, AllTabsWindow owner)
        {
            Tab = tab;
            _owner = owner;

            var card = new Border
            {
                Width = 330,
                Margin = new Thickness(6),
                Padding = new Thickness(10),
                CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(isActive ? 2 : 1),
                Classes = { "tab-card" },
            };
            card[!Border.BackgroundProperty] = new DynamicResourceExtension("SectionBackgroundBrush");
            card[!Border.BorderBrushProperty] = new DynamicResourceExtension(isActive ? "AccentBrush" : "BorderBrush");

            var stack = new StackPanel { Spacing = 8 };

            var top = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto") };
            top.Children.Add(Themed(new TextBlock { Text = tab.Title, FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center }, "PrimaryTextBrush"));
            _badgeText = new TextBlock { FontSize = 11, FontWeight = FontWeight.SemiBold };
            _badgeText[!TextBlock.ForegroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");
            _badge = new Border { CornerRadius = new CornerRadius(9), Padding = new Thickness(9, 1, 9, 2), BorderThickness = new Thickness(1), Child = _badgeText, Classes = { "badge" } };
            Grid.SetColumn(_badge, 1);
            top.Children.Add(_badge);
            stack.Children.Add(top);

            Picture = new TabThumbnail(tab.Session.Emulator) { Height = 190, Cursor = new Cursor(StandardCursorType.Hand) };
            ToolTip.SetTip(Picture, "Go to " + tab.Title);
            Picture.PointerPressed += (_, e) =>
            {
                e.Handled = true;
                _owner.Choose(Tab);
            };
            var frame = new Border { CornerRadius = new CornerRadius(4), ClipToBounds = true, BorderThickness = new Thickness(1), Child = Picture };
            frame[!Border.BorderBrushProperty] = new DynamicResourceExtension("BorderBrush");
            stack.Children.Add(frame);

            var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*") };
            _include = Themed(new CheckBox { Content = "Type here", IsChecked = true }, "PrimaryTextBrush");
            _include.IsCheckedChanged += (_, _) => _owner.UpdateSendButton();
            bottom.Children.Add(_include);
            _outcome = new TextBlock { FontSize = 12, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Right, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(8, 0, 0, 0) };
            Grid.SetColumn(_outcome, 1);
            bottom.Children.Add(_outcome);
            stack.Children.Add(bottom);

            card.Child = stack;
            View = card;
            Refresh();

            // The badge follows the connection; StatusChanged is raised off the UI thread.
            _onStatus = _ => Dispatcher.UIThread.Post(_owner.RefreshBadges);
            Tab.Session.StatusChanged += _onStatus;
        }

        /// <summary>
        /// Stops following the session (the window closed).
        /// </summary>
        public void Detach() => Tab.Session.StatusChanged -= _onStatus;

        public TabSession Tab { get; }

        public Border View { get; }

        public TabThumbnail Picture { get; }

        public Border Badge => _badge;

        public bool Included => _include.IsChecked == true;

        public string OutcomeText => _outcome.Text ?? string.Empty;

        public void Refresh()
        {
            bool connected = Tab.IsConnected;
            if (_shownConnected == connected) return;

            _shownConnected = connected;
            _badgeText.Text = connected ? "Connected" : "Offline";
            _badge[!Border.BackgroundProperty] = new DynamicResourceExtension(connected ? "SuccessBrush" : "DisabledTextBrush");
            _badge[!Border.BorderBrushProperty] = new DynamicResourceExtension(connected ? "SuccessBrush" : "DisabledTextBrush");
        }

        public void ShowOutcome(string? problem)
        {
            _outcome.Text = problem == null ? "typed" : problem;
            _outcome[!TextBlock.ForegroundProperty] = new DynamicResourceExtension(problem == null ? "SuccessBrush" : "ErrorBrush");
            ToolTip.SetTip(_outcome, problem ?? "The text was typed into this tab.");
        }
    }
}
