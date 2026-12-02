//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

using Avalonia.Controls;
using Avalonia.Layout;

using Dock.Avalonia.Controls;
using Dock.Model.Controls;
using Dock.Model.Core;
using Dock.Model.Mvvm;
using Dock.Model.Mvvm.Controls;

namespace RetroTerm.Desktop.Docking;

/// <summary>
/// One docked tool: the whole content of a tool window, as one dockable (UI style guide
/// section 5). The window is kept, hidden, while the tool is docked.
/// </summary>
public sealed class ToolDockable : Tool
{
    internal ToolDockable(string toolName, string title, ToolFrame frame, Window window)
    {
        ToolName = toolName;
        Frame = frame;
        Window = window;
        Id = toolName;
        Title = title;
        CanClose = true;
        CanFloat = true;
        CanPin = false;
    }

    /// <summary>The ui.tool name: log, protocol-monitor, and so on.</summary>
    public string ToolName { get; }

    /// <summary>The tool window's content with its Dock into main / Undock bar.</summary>
    internal ToolFrame Frame { get; }

    /// <summary>The tool's own window, hidden while it is docked.</summary>
    internal Window Window { get; }
}

/// <summary>
/// The main window's work area (tab strip, special-keys bar, terminal) as the dock's one
/// document. It cannot be closed, floated or dragged: the terminal keeps its place and the
/// tools dock beside it (UI style guide section 5).
/// </summary>
public sealed class WorkAreaDocument : Document
{
    private readonly Control _workArea;

    internal WorkAreaDocument(Control workArea)
    {
        _workArea = workArea;
        Id = "WorkArea";
        Title = "Terminals";
        CanClose = false;
        CanFloat = false;
        CanDrag = false;
        CanPin = false;
    }

    /// <summary>
    /// A new holder for the work area, for the dock's template (see ToolFrame.HostInNew: one
    /// parent only, so it leaves its old holder first).
    /// </summary>
    internal Control HostInNew()
    {
        if (_workArea.Parent is Decorator holder) holder.Child = null;
        return new Decorator { Child = _workArea };
    }
}

/// <summary>
/// The main window's dock: the work area in the middle, tools beside it. Built the first time a
/// tool is docked.
/// </summary>
public sealed class RetroTermDockFactory : Factory
{
    private readonly WorkAreaDocument _work;
    private IRootDock? _root;
    private ProportionalDock? _main;
    private DocumentDock? _workDock;

    internal RetroTermDockFactory(WorkAreaDocument work)
    {
        _work = work;
        DockableClosed += (_, e) =>
        {
            if (e.Dockable is ToolDockable tool) ToolClosedFromDock?.Invoke(tool);
        };
    }

    /// <summary>Raised when a docked tool was closed with the dock's own close button.</summary>
    internal event Action<ToolDockable>? ToolClosedFromDock;

    /// <summary>
    /// Raised when the user drags a docked tool out of the main window (or the dock asks to float
    /// it any other way). The tool goes back into its OWN RetroTerm window, never into the Dock
    /// library's floating window: that one has no Put back button, no theme of its own and no
    /// place in ui.state (Ronny, 2 December 2026). The arguments are the tool and where the dock
    /// wanted the window, in screen pixels (NaN when it did not say).
    /// </summary>
    internal event Action<ToolDockable, double, double, double, double>? ToolFloatRequested;

    /// <summary>
    /// The dock's float path. Dragging a tool out and dropping it outside every dock target
    /// arrives here (DockManager's window operation calls SplitToWindow), and so does a Float
    /// menu item. A RetroTerm tool is handed to <see cref="ToolFloatRequested"/> instead of being
    /// put into a new HostWindow; anything else would be the library's own and is refused, since
    /// the work area cannot float.
    /// </summary>
    /// <param name="dock">
    /// The dock the dockable was dragged from.
    /// </param>
    /// <param name="dockable">
    /// What was dragged.
    /// </param>
    /// <param name="x">
    /// Left edge the dock wanted for the new window.
    /// </param>
    /// <param name="y">
    /// Top edge the dock wanted.
    /// </param>
    /// <param name="width">
    /// Width the dock wanted.
    /// </param>
    /// <param name="height">
    /// Height the dock wanted.
    /// </param>
    public override void SplitToWindow(IDock dock, IDockable dockable, double x, double y, double width, double height)
    {
        if (dockable is ToolDockable tool)
            ToolFloatRequested?.Invoke(tool, x, y, width, height);
    }

    /// <summary>
    /// The same as the overload without options: a RetroTerm tool goes to its own window.
    /// </summary>
    /// <param name="dock">
    /// The dock the dockable was dragged from.
    /// </param>
    /// <param name="dockable">
    /// What was dragged.
    /// </param>
    /// <param name="x">
    /// Left edge the dock wanted for the new window.
    /// </param>
    /// <param name="y">
    /// Top edge the dock wanted.
    /// </param>
    /// <param name="width">
    /// Width the dock wanted.
    /// </param>
    /// <param name="height">
    /// Height the dock wanted.
    /// </param>
    /// <param name="options">
    /// The dock's window options; not used, the tool's own window has its own.
    /// </param>
    public override void SplitToWindow(IDock dock, IDockable dockable, double x, double y, double width, double height, DockWindowOptions? options)
    {
        SplitToWindow(dock, dockable, x, y, width, height);
    }

    /// <summary>
    /// The Float command: a RetroTerm tool goes to its own window, at no particular place.
    /// </summary>
    /// <param name="dockable">
    /// The dockable to float.
    /// </param>
    public override void FloatDockable(IDockable dockable)
    {
        if (dockable is ToolDockable tool)
            ToolFloatRequested?.Invoke(tool, double.NaN, double.NaN, double.NaN, double.NaN);
    }

    /// <summary>
    /// The Float command with options: the same as without.
    /// </summary>
    /// <param name="dockable">
    /// The dockable to float.
    /// </param>
    /// <param name="options">
    /// Not used.
    /// </param>
    public override void FloatDockable(IDockable dockable, DockWindowOptions? options)
    {
        FloatDockable(dockable);
    }

    /// <summary>The root of the layout. For tests.</summary>
    internal IRootDock? Root => _root;

    /// <summary>The dock holding the work area. For tests.</summary>
    internal IDock? WorkDock => _workDock;

    /// <inheritdoc/>
    public override IRootDock CreateLayout()
    {
        // A DocumentDock that cannot collapse stays in the layout as a drop target for tools
        // dragged back in (RetroCore found a ToolDock collapses when emptied and the target goes).
        _workDock = new DocumentDock
        {
            Id = "WorkDock",
            Title = "WorkDock",
            Proportion = 0.72,
            IsCollapsable = false,
            CanCreateDocument = false,
            ActiveDockable = _work,
            VisibleDockables = CreateList<IDockable>(_work),
        };

        _main = new ProportionalDock
        {
            Id = "MainLayout",
            Orientation = Dock.Model.Core.Orientation.Horizontal,
            IsCollapsable = false,
            ActiveDockable = _workDock,
            VisibleDockables = CreateList<IDockable>(_workDock),
        };

        IRootDock root = CreateRootDock();
        root.Id = "Root";
        root.Title = "Root";
        root.IsCollapsable = false;
        root.VisibleDockables = CreateList<IDockable>(_main);
        root.ActiveDockable = _main;
        root.DefaultDockable = _main;

        // These must not be null: a tool dropped on an edge goes into one of them, and with null
        // lists the drop fails and the tool is lost (found in RetroCore's DockFactory).
        root.LeftPinnedDockables = CreateList<IDockable>();
        root.RightPinnedDockables = CreateList<IDockable>();
        root.TopPinnedDockables = CreateList<IDockable>();
        root.BottomPinnedDockables = CreateList<IDockable>();
        root.PinnedDock = null;
        _root = root;
        return root;
    }

    /// <inheritdoc/>
    public override void InitLayout(IDockable layout)
    {
        DockableLocator = new Dictionary<string, Func<IDockable?>>
        {
            ["Root"] = () => _root,
            ["WorkArea"] = () => _work,
        };
        HostWindowLocator = new Dictionary<string, Func<IHostWindow?>>
        {
            [nameof(IDockWindow)] = () => new HostWindow(),
        };
        base.InitLayout(layout);
    }

    /// <summary>
    /// Docks a tool: into the dock that already holds tools, or a new one on the right of the
    /// work area.
    /// </summary>
    internal void AddTool(ToolDockable tool)
    {
        if (_main?.VisibleDockables == null) return;

        IToolDock? toolDock = FindToolDock(_main);
        if (toolDock == null)
        {
            var dock = new ToolDock
            {
                Id = "Tools",
                Title = "Tools",
                Proportion = 0.28,
                Alignment = Alignment.Right,
                VisibleDockables = CreateList<IDockable>(),
            };
            AddDockable(_main, new ProportionalDockSplitter { Id = "ToolsSplitter" });
            AddDockable(_main, dock);
            toolDock = dock;
        }

        AddDockable(toolDock, tool);
        SetActiveDockable(tool);
        SetFocusedDockable(toolDock, tool);
    }

    /// <summary>Takes a tool out of the layout, wherever the user dragged it.</summary>
    internal void RemoveTool(ToolDockable tool)
    {
        // Dock leaves Owner set after a remove; the owner's own list says whether it is there.
        if (tool.Owner is IDock owner && owner.VisibleDockables != null && owner.VisibleDockables.Contains(tool))
        {
            RemoveDockable(tool, true);
        }
    }

    /// <summary>The first tool dock under <paramref name="dock"/>, searched depth first.</summary>
    private static IToolDock? FindToolDock(IDock dock)
    {
        IList<IDockable>? list = dock.VisibleDockables;
        if (list == null) return null;
        for (int i = 0; i < list.Count; i++)
        {
            if (list[i] is IToolDock found) return found;
            if (list[i] is IDock child)
            {
                IToolDock? deeper = FindToolDock(child);
                if (deeper != null) return deeper;
            }
        }

        return null;
    }
}
