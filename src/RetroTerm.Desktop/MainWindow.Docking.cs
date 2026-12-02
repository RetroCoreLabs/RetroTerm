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

using Dock.Avalonia.Controls;
using Dock.Model.Core;

using RetroTerm.Core.Commands;
using RetroTerm.Desktop.Docking;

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
    private readonly Dictionary<string, ToolDockable> _dockedTools = new Dictionary<string, ToolDockable>(StringComparer.Ordinal);

    /// <summary>The frames put round each tool window's content, by ui.tool name, so the
    /// Dock into main / Undock button is the same object wherever the tool is.</summary>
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
    /// Puts the Dock into main button on a tool window that does not have it yet. Called after
    /// ui.tool.open has opened (or found) the window.
    /// </summary>
    private void AttachToolFrame(string tool, Window window)
    {
        if (_dockedTools.ContainsKey(tool)) return;
        if (window.Content is ToolFrame) return;
        if (window.Content is not Control content) return;

        window.Content = null;
        var frame = new ToolFrame(content, () => RunUiCommand("ui.tool.dock", "tool", tool), () => RunUiCommand("ui.tool.undock", "tool", tool));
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
        dockable.Window.Activate();
        return CommandResult.Ok(tool + " is in its own window");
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
        mainPanel.Children.Insert(at, _dockControl);
    }
}

/// <summary>
/// The frame round a tool window's content: a thin bar with the Dock into main button (or
/// Undock, while docked) above the content, which is left exactly as it was (UI style guide
/// section 5: a tool is one unit; without a mouse, the buttons dock and undock it).
/// </summary>
internal sealed class ToolFrame : DockPanel
{
    private readonly Button _button;
    private readonly Action _dock;
    private readonly Action _undock;
    private bool _isDocked;

    public ToolFrame(Control content, Action dock, Action undock)
    {
        _dock = dock;
        _undock = undock;
        Content = content;
        _button = new Button
        {
            Name = "DockToggleButton",
            Classes = { "Secondary" },
            Content = "Dock into main",
            Padding = new Thickness(10, 2),
            FontSize = 11,
            HorizontalAlignment = HorizontalAlignment.Right,
            Margin = new Thickness(0, 2, 4, 2),
        };
        ToolTip.SetTip(_button, "Put this tool inside the main window, beside the terminal");
        _button.Click += (_, _) =>
        {
            if (_isDocked) _undock();
            else _dock();
        };
        SetDock(_button, global::Avalonia.Controls.Dock.Top);
        Children.Add(_button);
        Children.Add(content);
    }

    /// <summary>The tool window's own content, untouched.</summary>
    public Control Content { get; }

    /// <summary>The Dock into main / Undock button. For tests.</summary>
    internal Button ToggleButton => _button;

    /// <summary>Whether the frame is in the dock now; switches the button's word.</summary>
    public bool IsDocked
    {
        get => _isDocked;
        set
        {
            _isDocked = value;
            _button.Content = value ? "Undock" : "Dock into main";
            ToolTip.SetTip(_button, value
                ? "Take this tool out of the main window into its own window"
                : "Put this tool inside the main window, beside the terminal");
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
