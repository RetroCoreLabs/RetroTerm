//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Styling;
using Dock.Avalonia.Controls;
using Dock.Model.Core;
using RetroTerm.Core.Commands;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Docking;
using RetroTerm.Desktop.Themes;

namespace RetroTerm.Desktop;

/// <summary>
/// Docking the tool windows into the main window (UI style guide section 5), with the
/// Dock.Avalonia library RetroCore uses. A tool docks as ONE unit: the window's whole content
/// moves into one dockable, its own panels untouched, and moves back into the same window when
/// it is undocked. The window object itself is kept (hidden) while the tool is docked, so the
/// code that talks to it - statistics, lamps, layouts - keeps working, and closing the docked
/// tool closes that window and runs its usual clean-up.
/// </summary>
/// <remarks>
/// The dock is built the first time a tool is docked, not at start-up: until then the main
/// window's work area (tab strip, special-keys bar, terminal) sits where it always did. When the
/// dock is built, the work area becomes the dock's one document, which cannot be closed, dragged
/// or floated, so the terminal keeps its place and tools dock beside it, never in place of it.
/// </remarks>
public partial class MainWindow
{
    private RetroTermDockFactory? _dockFactory;
    private DockControl? _dockControl;

    /// <summary>The docked tools by their ui.tool name.</summary>
    // Set by KeepDockedToolsAcrossRestarts: the real app writes the docked tools down on close.
    private bool _rememberDockedTools;

    private readonly Dictionary<string, ToolDockable> _dockedTools = new Dictionary<string, ToolDockable>(StringComparer.Ordinal);

    /// <summary>The frames put round each tool window's content, by ui.tool name, so the
    /// pop-out / back button is the same object wherever the tool is.</summary>
    private readonly Dictionary<string, ToolFrame> _toolFrames = new Dictionary<string, ToolFrame>(StringComparer.Ordinal);

    /// <summary>The dock's layout, or null before the first tool was docked. For tests.</summary>
    internal RetroTermDockFactory? DockFactoryForTesting => _dockFactory;

    /// <summary>True when the named tool is docked in the main window (or dragged out of it into
    /// one of the dock's own floating windows).</summary>
    internal bool IsToolDocked(string tool) => _dockedTools.ContainsKey(tool);

    /// <summary>
    /// True when a tool window is open: shown on its own, or docked (its window is hidden then).
    /// The checks that used to read IsVisible ask this instead, so a docked tool is not taken
    /// for a closed one and opened a second time.
    /// </summary>
    private bool IsToolWindowOpen(Window? window)
    {
        if (window == null) return false;
        if (window.IsVisible) return true;
        var docked = _dockedTools.GetEnumerator();
        while (docked.MoveNext())
        {
            if (ReferenceEquals(docked.Current.Value.Window, window)) return true;
        }

        return false;
    }

    /// <summary>
    /// Puts the pop-out / back button on a tool window that does not have it yet. Called after
    /// ui.tool.open has opened (or found) the window.
    /// </summary>
    private void AttachToolFrame(string tool, Window window)
    {
        if (_dockedTools.ContainsKey(tool)) return;
        if (window.Content is ToolFrame) return;
        if (window.Content is not Control content) return;

        window.Content = null;
        // The keyboard window adds its Attach to main window button to the same top bar.
        Control? extra = window is Views.VirtualKeyboardWindow keyboard ? keyboard.AttachButton : null;
        var frame = new ToolFrame(content, () => RunUiCommand("ui.tool.dock", "tool", tool), () => RunUiCommand("ui.tool.undock", "tool", tool), extra);
        _toolFrames[tool] = frame;
        window.Content = frame;
        window.Closed += (_, _) =>
        {
            if (_toolFrames.TryGetValue(tool, out ToolFrame? kept) && ReferenceEquals(kept, frame))
                _toolFrames.Remove(tool);
        };
    }

    /// <summary>What ui.tool.dock does: opens the tool if needed and docks it beside the terminal.</summary>
    internal CommandResult DockTool(string tool)
    {
        if (_dockedTools.ContainsKey(tool))
        {
            _dockFactory?.SetActiveDockable(_dockedTools[tool]);
            return CommandResult.Ok(tool + " is docked");
        }

        Window? window = FindToolWindow(tool);
        if (window == null)
        {
            CommandResult opened = OpenTool(tool);
            if (!opened.Success) return opened;
            window = FindToolWindow(tool);
            if (window == null) return CommandResult.Fail(tool + " did not open");
        }

        AttachToolFrame(tool, window);
        if (window.Content is not ToolFrame frame)
            return CommandResult.Fail(tool + " has no content to dock");

        EnsureDock();
        window.Content = null;
        window.Hide();
        frame.IsDocked = true;

        var dockable = new ToolDockable(tool, window.Title ?? tool, frame, window);
        _dockedTools[tool] = dockable;
        _dockFactory!.AddTool(dockable);
        // Hiding the window above ran before the tool counted as docked; the keyboard button
        // by the theme picker stays pressed while it is docked.
        SyncKeyboardButton();
        return CommandResult.Ok(tool + " is docked");
    }

    /// <summary>What ui.tool.undock does: takes the tool out of the dock and back into its own
    /// window, shown where it was.</summary>
    internal CommandResult UndockTool(string tool)
    {
        if (!_dockedTools.TryGetValue(tool, out ToolDockable? dockable))
        {
            return FindToolWindow(tool) != null
                ? CommandResult.Ok(tool + " is not docked")
                : CommandResult.Fail(tool + " is not open");
        }

        TakeOutOfDock(dockable);
        dockable.Window.Show(this);
        // The keyboard goes back under the main window when it was snapped there.
        if (tool == "virtual-keyboard" && _keyboardSnapped) PlaceKeyboard();
        dockable.Window.Activate();
        return CommandResult.Ok(tool + " is in its own window");
    }

    /// <summary>
    /// The tools docked now, as ui.tool names separated by commas, in the order they were docked.
    /// </summary>
    /// <returns>
    /// The list; empty when nothing is docked.
    /// </returns>
    internal string DockedToolList()
    {
        string[] names = new string[_dockedTools.Count];
        _dockedTools.Keys.CopyTo(names, 0);
        return string.Join(",", names);
    }

    /// <summary>
    /// Opens and docks each tool in a list made by <see cref="DockedToolList"/>, through the same
    /// steps ui.tool.open and ui.tool.dock take. A name this version does not know (a tool that
    /// was removed) is said on the bottom row, not skipped in silence.
    /// </summary>
    /// <param name="list">
    /// The ui.tool names, separated by commas.
    /// </param>
    internal void RestoreDockedTools(string list)
    {
        if (string.IsNullOrEmpty(list)) return;
        string[] names = list.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        for (int i = 0; i < names.Length; i++)
        {
            CommandResult opened = OpenTool(names[i]);
            CommandResult docked = opened.Success ? DockTool(names[i]) : opened;
            if (!docked.Success && _frame != null)
                ShowError("Could not dock " + names[i] + " again: " + docked.Error);
        }
    }

    /// <summary>
    /// Remembers the docked tools across a restart (Ronny, 2 December 2026): when the window
    /// opens it docks again what the preferences say, and when it closes it writes down what is
    /// docked. Only the real app calls this (App.axaml.cs); a test window that never calls it
    /// neither reads nor writes the user's preferences.
    /// </summary>
    internal void KeepDockedToolsAcrossRestarts()
    {
        Opened += (_, _) => RestoreDockedTools(ThemeManager.Instance.DockedTools);

        // Written in HandleCloseRequestAsync once the close is decided, before teardown closes
        // any tool, so the list is whole.
        _rememberDockedTools = true;
    }

    /// <summary>
    /// A docked tool was dragged out of the main window: it goes back into its own window, as
    /// ui.tool.undock does, and that window opens where the tool was dropped.
    /// </summary>
    /// <param name="dockable">
    /// The tool.
    /// </param>
    /// <param name="x">
    /// Left edge in screen pixels, or NaN for "where it was".
    /// </param>
    /// <param name="y">
    /// Top edge, or NaN.
    /// </param>
    /// <param name="width">
    /// Not used: the tool's window keeps its own size.
    /// </param>
    /// <param name="height">
    /// Not used.
    /// </param>
    private void OnToolDraggedOut(ToolDockable dockable, double x, double y, double width, double height)
    {
        UndockTool(dockable.ToolName);
        if (!double.IsNaN(x) && !double.IsNaN(y))
            dockable.Window.Position = new PixelPoint((int)x, (int)y);
    }

    /// <summary>
    /// Closes a docked tool as ui.tool.close and the dock's own close button do: it leaves the
    /// dock, and its window is closed (or, for the keyboard, hidden and kept, as its menu item does).
    /// </summary>
    private void CloseDockedTool(string tool)
    {
        if (!_dockedTools.TryGetValue(tool, out ToolDockable? dockable)) return;
        TakeOutOfDock(dockable);
        if (tool != "virtual-keyboard")
            dockable.Window.Close();
        SyncKeyboardButton();
    }

    /// <summary>Moves the frame back into its window and forgets the dockable. The window stays
    /// hidden; the caller shows or closes it.</summary>
    private void TakeOutOfDock(ToolDockable dockable)
    {
        _dockedTools.Remove(dockable.ToolName);
        _dockFactory?.RemoveTool(dockable);
        dockable.Frame.DetachFromHost();
        dockable.Frame.IsDocked = false;
        dockable.Window.Content = dockable.Frame;
    }

    /// <summary>
    /// Builds the dock the first time a tool is docked: the work area moves out of the main
    /// window's panel into the dock's document, and the dock takes its place.
    /// </summary>
    private void EnsureDock()
    {
        if (_dockControl != null) return;

        var mainPanel = this.FindControl<DockPanel>("MainDockPanel");
        var workArea = this.FindControl<DockPanel>("WorkArea");
        if (mainPanel == null || workArea == null)
            throw new InvalidOperationException("The main window has no work area to dock beside.");

        int at = mainPanel.Children.IndexOf(workArea);
        mainPanel.Children.Remove(workArea);

        _dockFactory = new RetroTermDockFactory(new WorkAreaDocument(workArea));
        _dockFactory.ToolClosedFromDock += dockable => CloseDockedTool(dockable.ToolName);
        _dockFactory.ToolFloatRequested += OnToolDraggedOut;
        var layout = _dockFactory.CreateLayout();
        _dockFactory.InitLayout(layout);

        _dockControl = new DockControl
        {
            Name = "ToolDock",
            Factory = _dockFactory,
            Layout = layout,
            InitializeFactory = false,
            InitializeLayout = false,
        };
        _dockControl.DataTemplates.Add(new FuncDataTemplate<ToolDockable>((dockable, _) => dockable.Frame.HostInNew(), supportsRecycling: false));
        _dockControl.DataTemplates.Add(new FuncDataTemplate<WorkAreaDocument>((document, _) => document.HostInNew(), supportsRecycling: false));

        // No "Terminals" tab row (Ronny, 2 December 2026): the work area is the dock's only
        // document and cannot be closed, dragged or floated, so a tab strip above it only takes room
        // and repeats the connection tabs. Dock has no switch for it; this style hides the
        // document tab strip inside this dock only. The tool docks keep their own tab rows.
        _dockControl.Styles.Add(new Style(x => x.OfType<DocumentControl>().Template().OfType<DocumentTabStrip>())
        {
            Setters = { new Setter(Visual.IsVisibleProperty, false) },
        });
        mainPanel.Children.Insert(at, _dockControl);
    }
}

/// <summary>
/// The frame round a tool window's content: a thin bar with RetroFrame's pop-out button, an icon
/// with the tooltip "Open in own window" or "Back to main window" (<see cref="RetroFrame.Avalonia.Controls.PopOutButton"/>), above the content, which is left exactly as it was (UI style
/// guide section 5: a tool is one unit; without a mouse, the button docks and undocks it).
/// </summary>
internal sealed class ToolFrame : DockPanel
{
    private readonly RetroFrame.Avalonia.Controls.PopOutButton _button;

    // The tool's own button in the bar, if it has one; shown only while it is in its own window.
    private readonly Control? _extra;

    public ToolFrame(Control content, Action dock, Action undock, Control? extra = null)
    {
        Content = content;
        // Starts in its own window, as a tool opens; IsDocked turns it round.
        var button = new RetroFrame.Avalonia.Controls.PopOutButton
        {
            Name = "PopOutButton",
            IsInOwnWindow = true,
            HorizontalAlignment = global::Avalonia.Layout.HorizontalAlignment.Right,
            Margin = new global::Avalonia.Thickness(0, 2, 4, 2),
        };
        button.Click += (_, _) =>
        {
            if (button.IsInOwnWindow) dock();
            else undock();
        };
        _button = button;
        if (extra == null)
        {
            SetDock(_button, global::Avalonia.Controls.Dock.Top);
            Children.Add(_button);
        }
        else
        {
            // One bar: the tool's own button on the left, the pop-out button on the right.
            _extra = extra;
            var bar = new DockPanel();
            SetDock(_button, global::Avalonia.Controls.Dock.Right);
            bar.Children.Add(_button);
            bar.Children.Add(extra);
            SetDock(bar, global::Avalonia.Controls.Dock.Top);
            Children.Add(bar);
        }

        Children.Add(content);
    }

    /// <summary>The tool window's own content, untouched.</summary>
    public Control Content { get; }

    /// <summary>The pop-out / back button. For tests.</summary>
    internal RetroFrame.Avalonia.Controls.PopOutButton ToggleButton => _button;

    /// <summary>Whether the frame is in the dock now; switches the button's icon and tooltip.</summary>
    public bool IsDocked
    {
        get => !_button.IsInOwnWindow;
        set
        {
            _button.IsInOwnWindow = !value;
            if (_extra != null) _extra.IsVisible = !value;
        }
    }

    /// <summary>
    /// A new holder for the frame, for the dock's template. The dock may build a new view for the
    /// same dockable (when it is dragged to another place); a control can have one parent only,
    /// so the frame leaves the holder it was in first.
    /// </summary>
    public Control HostInNew()
    {
        DetachFromHost();
        return new Decorator { Child = this };
    }

    /// <summary>Takes the frame out of whatever holds it now.</summary>
    public void DetachFromHost()
    {
        if (Parent is Decorator holder) holder.Child = null;
        else if (Parent is ContentControl owner) owner.Content = null;
    }
}
