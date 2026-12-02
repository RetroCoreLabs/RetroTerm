//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;

namespace RetroTerm.Desktop.Controls;

/// <summary>
/// THE one button that moves a window between the main window and a window of its own (UI style
/// guide section 5, "The Put back button"). Every window that can be popped out uses this control
/// and no other: a popped-out terminal tab, and every tool window (keyboard, log, monitors). In its
/// own window it reads "Put back" and puts the window back into the main window; inside the main
/// window it reads "Pop out" and takes it out again. Same words, same place (the right end of a
/// thin bar at the top), same look (the theme's Secondary button) everywhere, so the user learns
/// it once.
/// </summary>
/// <remarks>
/// <para>
/// The button only says and shows; what happens is the caller's: each window passes the action
/// that runs its ui command (ui.tab.putback, ui.tool.dock, ui.tool.undock), so a click, the
/// keyboard and an MCP client all go through the same command (style guide section 13).
/// </para>
/// <para>
/// Colours come from the theme: the Secondary button class in the app's styles. Nothing is set
/// by hand here.
/// </para>
/// </remarks>
internal sealed class PutBackButton : Button
{
    /// <summary>The word while the window is in a window of its own.</summary>
    public const string PutBackText = "Put back";

    /// <summary>The word while the window is inside the main window.</summary>
    public const string PopOutText = "Pop out";

    private readonly string _what;

    private bool _isInMainWindow;

    /// <summary>
    /// Makes the button. It starts in the "Put back" state: the window is in a window of its own.
    /// </summary>
    /// <param name="what">
    /// What is moved, for the tooltip: "this tab", "this tool".
    /// </param>
    /// <param name="click">
    /// What a click does now; the caller reads <see cref="IsInMainWindow"/> to know which way.
    /// </param>
    public PutBackButton(string what, Action click)
    {
        _what = what;
        Name = "PutBackButton";
        Classes.Add("Secondary");
        Padding = new Thickness(10, 2);
        FontSize = 11;
        HorizontalAlignment = HorizontalAlignment.Right;
        Margin = new Thickness(0, 2, 4, 2);
        Click += (_, _) => click();
        ShowState();
    }

    /// <summary>
    /// Whether the window is inside the main window now; switches the word and the tooltip.
    /// </summary>
    public bool IsInMainWindow
    {
        get => _isInMainWindow;
        set
        {
            _isInMainWindow = value;
            ShowState();
        }
    }

    private void ShowState()
    {
        Content = _isInMainWindow ? PopOutText : PutBackText;
        ToolTip.SetTip(this, _isInMainWindow
            ? "Take " + _what + " out of the main window into a window of its own"
            : "Put " + _what + " back into the main window");
    }
}
