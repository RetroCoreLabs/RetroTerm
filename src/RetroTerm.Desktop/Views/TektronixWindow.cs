//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Markup.Xaml.MarkupExtensions;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Models;

namespace RetroTerm.Desktop.Views;

/// <summary>
/// The Tektronix window of an XTERM tab: the Tektronix picture and its text, in a window of its
/// own beside the main window, as a real xterm shows its "tektronix(Tek)" window (BUGS.md B74).
/// </summary>
/// <remarks>
/// <para>
/// xterm manual, DESCRIPTION: the VT and Tektronix screens "each have their own window so that you
/// can edit text in one and look at graphics in the other", and "both windows may be displayed at
/// the same time". Seen by Ronny on 10 December 2026: gnuplot in a real xterm opened a separate
/// window titled "tektronix(Tek)" holding the plot.
/// </para>
/// <para>
/// The window holds a second <see cref="TerminalCanvas"/> on the tab's own emulator with
/// <see cref="TerminalCanvas.ShowsTektronixWindow"/> on: it draws only the Tektronix picture, and
/// the cross-hair and mouse picks of a Tektronix pick (GIN) happen here. Keys typed here go to the
/// same session as the tab's. Closing the window hides the picture; the tab and its session are
/// not touched, and the next Tektronix drawing opens it again.
/// </para>
/// </remarks>
public sealed class TektronixWindow : Window
{
    private readonly TabSession? _tab;

    /// <summary>
    /// The canvas that draws the Tektronix picture.
    /// </summary>
    internal TerminalCanvas Canvas { get; }

    /// <summary>
    /// The tab this window belongs to.
    /// </summary>
    internal TabSession? Tab => _tab;

    /// <summary>
    /// Raised when a key typed in this window produces input for the host.
    /// </summary>
    public event Action<string>? InputReceived;

    /// <summary>
    /// Initializes a new instance of the <see cref="TektronixWindow"/> class with no tab, for the
    /// window smoke tests that build every window.
    /// </summary>
    public TektronixWindow()
    {
        Canvas = new TerminalCanvas { ShowsTektronixWindow = true };
        BuildLayout();
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="TektronixWindow"/> class for an XTERM tab.
    /// </summary>
    /// <param name="tab">
    /// The tab whose Tektronix picture this window shows.
    /// </param>
    public TektronixWindow(TabSession tab)
    {
        _tab = tab ?? throw new ArgumentNullException(nameof(tab));
        Canvas = new TerminalCanvas { ShowsTektronixWindow = true };
        Canvas.SetEmulator(tab.Session.Emulator);
        Canvas.InputReceived += OnCanvasInput;

        // The tab's colours, now and whenever they change.
        var theme = tab.Control.CurrentTheme;
        if (theme != null)
        {
            Canvas.SetTheme(theme);
        }

        tab.Control.ThemeApplied += OnThemeApplied;
        tab.TitleChanged += OnTitleChanged;

        BuildLayout();
        OnTitleChanged();
    }

    private void BuildLayout()
    {
        MinWidth = 320;
        MinHeight = 240;
        Width = 820;
        Height = 640;
        this[!BackgroundProperty] = new DynamicResourceExtension("WindowBackgroundBrush");
        Canvas.HorizontalAlignment = HorizontalAlignment.Stretch;
        Canvas.VerticalAlignment = VerticalAlignment.Stretch;
        Content = Canvas;
        Title = "RetroTerm - Tektronix";
    }

    private void OnCanvasInput(string input) => InputReceived?.Invoke(input);

    private void OnThemeApplied(RetroTerm.Core.Terminal.Buffer.TerminalTheme theme) => Canvas.SetTheme(theme);

    private void OnTitleChanged()
    {
        // xterm names its window "tektronix(Tek)"; the tab's name says which session it is.
        Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            Title = _tab == null ? "RetroTerm - Tektronix" : $"{_tab.Title} - Tektronix");
    }

    /// <inheritdoc/>
    protected override void OnClosed(EventArgs e)
    {
        if (_tab != null)
        {
            _tab.Control.ThemeApplied -= OnThemeApplied;
            _tab.TitleChanged -= OnTitleChanged;
        }

        Canvas.InputReceived -= OnCanvasInput;
        base.OnClosed(e);
    }
}
