//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Desktop.Rendering;

namespace RetroTerm.Desktop.Controls;

/// <summary>
/// A small live picture of one tab's screen, for the All Tabs window (PLAN.md item 23, ZOC's tab
/// overview).
/// </summary>
/// <remarks>
/// <para>
/// Drawn by the real <see cref="TerminalRenderer"/>, shrunk with the renderer's own scale, so the
/// picture is the tab's own font, colours and graphics and not a second, simpler drawing of them.
/// A background tab's control is not laid out (only the chosen tab is in the window), so it cannot
/// be photographed; a second renderer on the same emulator can draw it.
/// </para>
/// <para>
/// That is safe because the renderer only ever reads <see cref="TerminalEmulatorBase.LatestFrame"/>,
/// the frame the session pump publishes after every batch of data, and reading it does not take it
/// away from the tab's own canvas.
/// </para>
/// <para>
/// It redraws only when the tab got new screen data: the emulator raises Invalidated right after
/// each frame it publishes (TerminalEmulatorBase.OnInvalidated), on the session thread, and the
/// picture then asks the UI thread for ONE redraw. Several frames arriving before that redraw is
/// drawn share it, and an idle tab costs nothing. Until 1 December 2026 every picture was redrawn
/// twice a second on a timer whether anything had changed or not (Ronny's decision to change it).
/// </para>
/// </remarks>
public sealed class TabThumbnail : Control, IDisposable
{
    private readonly TerminalEmulatorBase _emulator;
    private readonly TerminalRenderer _renderer;
    private bool _disposed;

    // 1 while a redraw has been asked of the UI thread and not yet drawn; set from the session
    // thread, cleared on the UI thread, so it is read and written with Interlocked.
    private int _redrawPending;
    private int _redrawRequests;

    /// <summary>
    /// Creates a picture of an emulator's screen.
    /// </summary>
    /// <param name="emulator">
    /// The tab's emulator.
    /// </param>
    public TabThumbnail(TerminalEmulatorBase emulator)
    {
        _emulator = emulator ?? throw new ArgumentNullException(nameof(emulator));
        _renderer = new TerminalRenderer(emulator);

        // The tab's own colours (its canvas hands the theme to the emulator, SetTheme).
        if (emulator.DisplayTheme != null)
        {
            _renderer.SetTheme(emulator.DisplayTheme);
        }

        _emulator.Invalidated += OnScreenChanged;
        DetachedFromVisualTree += (_, _) => Dispose();
    }

    /// <summary>
    /// How many redraws the picture has asked for because its tab got new screen data (for tests:
    /// an idle tab must ask for none).
    /// </summary>
    public int RedrawRequestsForTesting => Volatile.Read(ref _redrawRequests);

    /// <summary>
    /// The tab's screen changed (a frame was published). Runs on the session thread.
    /// </summary>
    private void OnScreenChanged()
    {
        if (_disposed) return;
        if (Interlocked.Exchange(ref _redrawPending, 1) == 1) return;
        Interlocked.Increment(ref _redrawRequests);
        Dispatcher.UIThread.Post(() =>
        {
            Volatile.Write(ref _redrawPending, 0);
            if (!_disposed) InvalidateVisual();
        });
    }

    /// <summary>
    /// The emulator drawn.
    /// </summary>
    public TerminalEmulatorBase Emulator => _emulator;

    /// <inheritdoc/>
    public override void Render(DrawingContext context)
    {
        if (_disposed) return;

        var frame = _emulator.LatestFrame;
        int columns = frame?.Width ?? _emulator.Width;
        int rows = frame?.Height ?? _emulator.Height;
        Size natural = _renderer.CalculateSize(columns, rows);
        if (natural.Width <= 0 || natural.Height <= 0 || Bounds.Width <= 0 || Bounds.Height <= 0) return;

        // Fit inside, keep the shape, centre; the space around is the screen's own background.
        double scale = Math.Min(Bounds.Width / natural.Width, Bounds.Height / natural.Height);
        double x = (Bounds.Width - (natural.Width * scale)) / 2;
        double y = (Bounds.Height - (natural.Height * scale)) / 2;
        context.FillRectangle(new SolidColorBrush(_renderer.DefaultBackgroundColor), new Rect(Bounds.Size));
        using (context.PushClip(new Rect(Bounds.Size)))
        using (context.PushTransform(Matrix.CreateTranslation(x, y)))
        {
            _renderer.Render(context, natural, 0, scale);
        }
    }

    /// <summary>
    /// Stops the renderer's cursor blink timer.
    /// </summary>
    public void Dispose()
    {
        if (_disposed) return;
        _disposed = true;
        _emulator.Invalidated -= OnScreenChanged;
        _renderer.Dispose();
    }
}
