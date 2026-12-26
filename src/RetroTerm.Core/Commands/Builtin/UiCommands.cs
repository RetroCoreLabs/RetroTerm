//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;

using RetroTerm.Core.Session;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// A command that acts on the application rather than on one session: a window, a tab, the theme,
/// the keyboard capture. It needs no open session, so the MCP tool for it takes no sessionId
/// (UI style guide section 13: the MCP server can do everything the user can do on screen,
/// including before anything is connected).
/// </summary>
public interface IAppCommand : ISessionCommand
{
    /// <summary>
    /// Runs the command.
    /// </summary>
    /// <param name="args">
    /// The parsed and checked arguments.
    /// </param>
    /// <param name="cancellationToken">
    /// Cancels the wait for the UI thread.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> ExecuteAsync(CommandArgs args, CancellationToken cancellationToken);
}

/// <summary>
/// What the desktop does for the <c>ui.*</c> commands. Each call runs on the UI thread, so the
/// screen changes live, exactly as if the user had done it (UI style guide section 13). Every
/// answer is a <see cref="CommandResult"/>: what is now true, or in plain words why nothing was done.
/// </summary>
public interface IUiHost
{
    /// <summary>
    /// Describes what the user sees: the tabs and which is active, the open windows and tools with
    /// their sizes and positions, the theme and the keyboard capture.
    /// </summary>
    /// <returns>
    /// The description, one item per line.
    /// </returns>
    Task<CommandResult> DescribeAsync();

    /// <summary>
    /// Makes a tab the active one.
    /// </summary>
    /// <param name="tab">
    /// "next", "previous", the tab's number from 1, or its name.
    /// </param>
    /// <returns>
    /// The tab now active, or why not.
    /// </returns>
    Task<CommandResult> SwitchTabAsync(string tab);

    /// <summary>
    /// Pops a tab out into its own window.
    /// </summary>
    /// <param name="tab">
    /// The tab, as for <see cref="SwitchTabAsync"/>; null or empty for the active tab.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> PopOutAsync(string? tab);

    /// <summary>
    /// Opens or closes the Tektronix window of an XTERM tab (BUGS.md B74), the window a real xterm
    /// shows its Tektronix screen in.
    /// </summary>
    /// <param name="tab">
    /// The tab, as for <see cref="SwitchTabAsync"/>; null or empty for the active tab.
    /// </param>
    /// <param name="open">
    /// True to open (or bring forward) the window, false to close it.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> TektronixWindowAsync(string? tab, bool open);

    /// <summary>
    /// Puts a popped-out tab back into the main window, as its window's Put back button does.
    /// </summary>
    /// <param name="tab">
    /// The popped-out tab's name; null or empty when exactly one tab is popped out.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> PutBackAsync(string? tab);

    /// <summary>
    /// Changes the theme; it applies at once and is saved.
    /// </summary>
    /// <param name="theme">
    /// The theme's name as the theme list shows it.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> SetThemeAsync(string theme);

    /// <summary>
    /// Moves a window, resizes it, or both.
    /// </summary>
    /// <param name="window">
    /// "main", a tool name from <see cref="UiCommands.ToolNames"/>, or a popped-out tab's name.
    /// </param>
    /// <param name="x">
    /// The new left edge in screen pixels, or null to keep it.
    /// </param>
    /// <param name="y">
    /// The new top edge, or null to keep it.
    /// </param>
    /// <param name="width">
    /// The new width, or null to keep it.
    /// </param>
    /// <param name="height">
    /// The new height, or null to keep it.
    /// </param>
    /// <returns>
    /// The window's position and size now.
    /// </returns>
    Task<CommandResult> PlaceWindowAsync(string window, int? x, int? y, int? width, int? height);

    /// <summary>
    /// Opens a tool window, or brings the open one to the front.
    /// </summary>
    /// <param name="tool">
    /// A name from <see cref="UiCommands.ToolNames"/>.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> OpenToolAsync(string tool);

    /// <summary>
    /// Closes a tool window.
    /// </summary>
    /// <param name="tool">
    /// A name from <see cref="UiCommands.ToolNames"/>.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> CloseToolAsync(string tool);

    /// <summary>
    /// Docks a tool into the main window beside the terminal, as one unit (UI style guide
    /// section 5), opening it first when it is not open.
    /// </summary>
    /// <param name="tool">
    /// A name from <see cref="UiCommands.ToolNames"/>.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> DockToolAsync(string tool);

    /// <summary>
    /// Takes a docked tool out of the main window into its own window again.
    /// </summary>
    /// <param name="tool">
    /// A name from <see cref="UiCommands.ToolNames"/>.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> UndockToolAsync(string tool);

    /// <summary>
    /// Gives the keyboard to the active terminal, or back to RetroTerm.
    /// </summary>
    /// <param name="capture">
    /// True to give it to the terminal.
    /// </param>
    /// <returns>
    /// Where the keys go now.
    /// </returns>
    Task<CommandResult> SetKeyboardCaptureAsync(bool capture);

    /// <summary>
    /// Hooks the virtual keyboard's own window back on under the main window, so it moves with it.
    /// </summary>
    /// <returns>
    /// Whether it is hooked on now, or why it could not be.
    /// </returns>
    Task<CommandResult> AttachVirtualKeyboardAsync();

    /// <summary>
    /// Opens the Settings tab, or presses its Save or Cancel button.
    /// </summary>
    /// <param name="action">
    /// "open", "save" or "cancel".
    /// </param>
    /// <returns>
    /// What happened; a Save that could not write the file fails with the reason.
    /// </returns>
    Task<CommandResult> SettingsAsync(string action);

    /// <summary>
    /// Opens the Settings tab at one section, or brings it to the front at that section. Help,
    /// About runs it for the About section (UI style guide section 4: there is no About window).
    /// </summary>
    /// <param name="section">
    /// The section's title as the list shows it, in any case: Appearance, Kermit, ..., About.
    /// </param>
    /// <returns>
    /// What happened, or the sections there are when there is no such section.
    /// </returns>
    Task<CommandResult> OpenSettingsSectionAsync(string section);

    /// <summary>
    /// Lists the pop-ups open now (questions, confirmations, errors), newest last: each one's
    /// question and its buttons' words.
    /// </summary>
    /// <returns>
    /// The list, or that none is open.
    /// </returns>
    Task<CommandResult> ListDialogsAsync();

    /// <summary>
    /// Presses a button of the newest pop-up by its words, as a person would.
    /// </summary>
    /// <param name="words">
    /// The words on the button, in any case: "Save", "Don't save", "Cancel".
    /// </param>
    /// <returns>
    /// What was pressed, or why not, with the words there are.
    /// </returns>
    Task<CommandResult> PressDialogButtonAsync(string words);

    /// <summary>
    /// Sets the side panel of connections: open, a narrow strip of icons, or hidden.
    /// </summary>
    /// <param name="state">
    /// "open", "narrow" or "hidden"; "next" moves to the next one, as Ctrl+B does.
    /// </param>
    /// <returns>
    /// The state it is in now.
    /// </returns>
    Task<CommandResult> SidePanelAsync(string state);

    /// <summary>
    /// Opens a saved connection (the address book of Manage Connections) by its name, as a click
    /// on it in the side panel does: brings the tab already open for it to the front, or connects
    /// it in a new tab.
    /// </summary>
    /// <param name="name">
    /// The saved connection's name, any case (CONNLIST shows them).
    /// </param>
    /// <returns>
    /// What happened, or why not.
    /// </returns>
    Task<CommandResult> OpenSavedConnectionAsync(string name);

    /// <summary>
    /// Opens ANOTHER session of a saved connection in a new tab, also when one is already open:
    /// the side panel row's right-click menu, "Open another connection" (UI style guide
    /// section 3, starting a thing from the side panel).
    /// </summary>
    /// <param name="name">
    /// The saved connection's name, any case (CONNLIST shows them).
    /// </param>
    /// <returns>
    /// What happened, or why not.
    /// </returns>
    Task<CommandResult> OpenAnotherConnectionAsync(string name);

    /// <summary>
    /// Opens Manage Connections with a saved connection chosen: the side panel row's
    /// "Edit settings...". Answers once the window is open.
    /// </summary>
    /// <param name="name">
    /// The saved connection's name, any case (CONNLIST shows them).
    /// </param>
    /// <returns>
    /// What happened, or why not.
    /// </returns>
    Task<CommandResult> EditSavedConnectionAsync(string name);

    /// <summary>
    /// Sets which theme is in use: always the chosen light theme, always the chosen dark theme,
    /// or the one that matches Windows. The three mode buttons of the theme picker run it.
    /// </summary>
    /// <param name="mode">
    /// "light", "dark" or "windows".
    /// </param>
    /// <returns>
    /// What happened, or why not.
    /// </returns>
    Task<CommandResult> SetThemeModeAsync(string mode);

    /// <summary>
    /// Draws the icons of the side panel and the menus in their colours, or all in the text
    /// colour. The "Coloured icons" box in Settings, Appearance runs it.
    /// </summary>
    /// <param name="coloured">
    /// True for coloured icons.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> SetColouredIconsAsync(bool coloured);

    /// <summary>
    /// Lists the saved printer connections (IBM 3287 and line printers), as the Printers window
    /// does: name, on or off, state with its reason, and host address and port.
    /// </summary>
    /// <returns>
    /// One line per printer, or a line saying there are none.
    /// </returns>
    Task<CommandResult> ListPrintersAsync();

    /// <summary>
    /// Switches a saved printer on or off and saves it, as its switch in the Printers window does.
    /// </summary>
    /// <param name="name">
    /// The printer connection's name.
    /// </param>
    /// <param name="on">
    /// True to switch it on.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> SwitchPrinterAsync(string name, bool on);

    /// <summary>
    /// Lists every printer job logged, newest first, as the Printers window's Job log page does.
    /// </summary>
    /// <returns>
    /// One line per job, or a line saying there are none.
    /// </returns>
    Task<CommandResult> ListPrinterJobsAsync();

    /// <summary>
    /// Changes a saved printer's host address and port and saves it, as Apply address in the
    /// Printers window does; a printer that is on connects again at the new address.
    /// </summary>
    /// <param name="name">
    /// The printer connection's name.
    /// </param>
    /// <param name="host">
    /// The host name or address.
    /// </param>
    /// <param name="port">
    /// The TCP port, 1 to 65535.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> SetPrinterAddressAsync(string name, string host, int port);

    /// <summary>
    /// Sets how the tabs look: two lines (name, and the connection state under it) or one-line
    /// cards. The shared Tab style choice in Settings, Appearance runs it.
    /// </summary>
    /// <param name="style">
    /// twolines or card.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    Task<CommandResult> SetTabStyleAsync(string style);
}

/// <summary>
/// One <c>ui.*</c> command: its name, help and parameters, and what it asks the
/// <see cref="IUiHost"/> to do. The menu items, buttons and shortcuts in the desktop run the
/// same commands through the registry, so a behaviour cannot exist on one surface only.
/// </summary>
public sealed class UiCommand : IAppCommand
{
    private readonly IUiHost _host;
    private readonly Func<IUiHost, CommandArgs, Task<CommandResult>> _run;

    /// <summary>
    /// Builds one command.
    /// </summary>
    /// <param name="host">
    /// The desktop.
    /// </param>
    /// <param name="name">
    /// The command's name, ui.thing.verb.
    /// </param>
    /// <param name="summary">
    /// One line for the help.
    /// </param>
    /// <param name="example">
    /// A usable example.
    /// </param>
    /// <param name="parameters">
    /// Its parameters.
    /// </param>
    /// <param name="run">
    /// What it does.
    /// </param>
    public UiCommand(IUiHost host, string name, string summary, string example,
        IReadOnlyList<CommandParameter> parameters, Func<IUiHost, CommandArgs, Task<CommandResult>> run)
    {
        _host = host ?? throw new ArgumentNullException(nameof(host));
        Name = name;
        Summary = summary;
        Example = example;
        Parameters = parameters;
        _run = run ?? throw new ArgumentNullException(nameof(run));
    }

    /// <summary>
    /// Gets the command's name.
    /// </summary>
    public string Name { get; }

    /// <summary>
    /// Gets the one-line help.
    /// </summary>
    public string Summary { get; }

    /// <summary>
    /// Gets the example.
    /// </summary>
    public string Example { get; }

    /// <summary>
    /// Gets the parameters.
    /// </summary>
    public IReadOnlyList<CommandParameter> Parameters { get; }

    /// <summary>
    /// Gets a value indicating whether the command writes output: every ui command says what is
    /// true afterwards.
    /// </summary>
    public bool ProducesOutput => true;

    /// <summary>
    /// Gets a value indicating whether the command needs an open session: no.
    /// </summary>
    public bool NeedsSession => false;

    /// <summary>
    /// Runs the command.
    /// </summary>
    /// <param name="args">
    /// The arguments.
    /// </param>
    /// <param name="cancellationToken">
    /// Not used; a UI change is immediate.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    public Task<CommandResult> ExecuteAsync(CommandArgs args, CancellationToken cancellationToken)
    {
        return _run(_host, args);
    }

    /// <summary>
    /// Runs the command from a script, where a session is at hand but not needed.
    /// </summary>
    /// <param name="session">
    /// Not used.
    /// </param>
    /// <param name="args">
    /// The arguments.
    /// </param>
    /// <param name="cancellationToken">
    /// Not used.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
    {
        return _run(_host, args);
    }
}

/// <summary>
/// The <c>ui.*</c> commands (UI style guide section 13): every UI action is a named command that
/// the menu, the buttons, the shortcuts, scripts and the MCP server all call.
/// </summary>
public static class UiCommands
{
    /// <summary>
    /// The tool windows <c>ui.tool.open</c> and <c>ui.tool.close</c> know, by the names the
    /// desktop keeps them under.
    /// </summary>
    public static readonly IReadOnlyList<string> ToolNames = new[]
    {
        "log", "protocol-monitor", "gateway-debug", "gateway-statistics", "printed-files",
        "keyboard-reference", "virtual-keyboard", "kermit-debug", "opcom-debug", "mcp-log",
        "script-editor", "script-console", "printers",
    };

    /// <summary>
    /// The states <c>ui.sidepanel</c> takes.
    /// </summary>
    public static readonly IReadOnlyList<string> SidePanelStates = new[] { "open", "narrow", "hidden", "next" };

    /// <summary>
    /// Adds every ui command to a registry.
    /// </summary>
    /// <param name="registry">
    /// The registry.
    /// </param>
    /// <param name="host">
    /// The desktop.
    /// </param>
    public static void RegisterAll(CommandRegistry registry, IUiHost host)
    {
        if (registry == null) throw new ArgumentNullException(nameof(registry));
        if (host == null) throw new ArgumentNullException(nameof(host));

        var none = Array.Empty<CommandParameter>();

        registry.Register(new UiCommand(host, "ui.state",
            "Describe what is on screen: tabs, open windows and tools with size and position, theme, keyboard capture",
            "ui.state", none, (h, a) => h.DescribeAsync()));

        registry.Register(new UiCommand(host, "ui.tab.switch",
            "Make a tab the active one, as clicking it or Ctrl+Tab does",
            "ui.tab.switch tab=next",
            new[]
            {
                new CommandParameter("tab", CommandParameterType.String, required: true, defaultValue: null,
                    "next, previous, the tab's number counting from 1, or its name"),
            },
            (h, a) => h.SwitchTabAsync((a.GetString("tab") ?? string.Empty))));

        registry.Register(new UiCommand(host, "ui.tab.popout",
            "Pop a tab out into its own window",
            "ui.tab.popout",
            new[]
            {
                new CommandParameter("tab", CommandParameterType.String, required: false, defaultValue: null,
                    "The tab's number or name; the active tab when left out"),
            },
            (h, a) => h.PopOutAsync(a.Contains("tab") ? (a.GetString("tab") ?? string.Empty) : null)));

        registry.Register(new UiCommand(host, "ui.tab.tektronix",
            "Open or close the Tektronix window of an XTERM tab, where xterm draws its Tektronix graphics",
            "ui.tab.tektronix open=true",
            new[]
            {
                new CommandParameter("tab", CommandParameterType.String, required: false, defaultValue: null,
                    "The tab's number or name; the active tab when left out"),
                new CommandParameter("open", CommandParameterType.Bool, required: false, defaultValue: "true",
                    "true opens the window or brings it forward, false closes it"),
            },
            (h, a) => h.TektronixWindowAsync(a.Contains("tab") ? (a.GetString("tab") ?? string.Empty) : null,
                a.GetBool("open", true))));

        registry.Register(new UiCommand(host, "ui.tab.putback",
            "Put a popped-out tab back into the main window, as its Put back button does",
            "ui.tab.putback",
            new[]
            {
                new CommandParameter("tab", CommandParameterType.String, required: false, defaultValue: null,
                    "The popped-out tab's name; may be left out when only one tab is popped out"),
            },
            (h, a) => h.PutBackAsync(a.Contains("tab") ? (a.GetString("tab") ?? string.Empty) : null)));

        registry.Register(new UiCommand(host, "ui.theme.set",
            "Change the theme; it applies at once and is saved",
            "ui.theme.set theme=Light",
            new[]
            {
                new CommandParameter("theme", CommandParameterType.String, required: true, defaultValue: null,
                    "The theme's name as Preferences lists it, for example Dark, Light or Nord"),
            },
            (h, a) => h.SetThemeAsync((a.GetString("theme") ?? string.Empty))));

        registry.Register(new UiCommand(host, "ui.theme.mode",
            "Use the chosen light theme, the chosen dark theme, or the one that matches Windows; it applies at once and is saved",
            "ui.theme.mode mode=windows",
            new[]
            {
                new CommandParameter("mode", CommandParameterType.String, required: true, defaultValue: null,
                    "light, dark or windows"),
            },
            (h, a) => h.SetThemeModeAsync(a.GetString("mode") ?? string.Empty)));

        registry.Register(new UiCommand(host, "ui.icons.coloured",
            "Draw the icons in their colours, or all in the text colour, as the Coloured icons box in Settings does; it applies at once and is saved",
            "ui.icons.coloured on=false",
            new[]
            {
                new CommandParameter("on", CommandParameterType.Bool, required: true, defaultValue: null,
                    "true for coloured icons, false for icons in the text colour"),
            },
            (h, a) => h.SetColouredIconsAsync(a.GetBool("on", true))));

        // The Printers window's own work, so a script or MCP can do it too (PLAN.md Q5c, every
        // 3270 feature reachable over MCP; 26 December 2026).
        registry.Register(new UiCommand(host, "ui.printers.list",
            "List the saved printer connections (IBM 3287 and line printers) as the Printers window does: on or off, state and why, host and port",
            "ui.printers.list", none, (h, a) => h.ListPrintersAsync()));

        registry.Register(new UiCommand(host, "ui.printers.switch",
            "Switch a saved printer on or off, as its switch in the Printers window does; it is saved, and on connects it",
            "ui.printers.switch name=\"3287\" on=true",
            new[]
            {
                new CommandParameter("name", CommandParameterType.String, required: true, defaultValue: null,
                    "the printer connection's name, as ui.printers.list gives it"),
                new CommandParameter("on", CommandParameterType.Bool, required: true, defaultValue: null,
                    "true to switch it on, false to switch it off"),
            },
            (h, a) => h.SwitchPrinterAsync(a.GetString("name") ?? string.Empty, a.GetBool("on", false))));

        registry.Register(new UiCommand(host, "ui.printers.jobs",
            "List every printer job logged, newest first, as the Job log page of the Printers window does: time, printer, job number, pages, how it ended and where it went",
            "ui.printers.jobs", none, (h, a) => h.ListPrinterJobsAsync()));

        registry.Register(new UiCommand(host, "ui.printers.address",
            "Change a saved printer's host address and port, as Apply address in the Printers window does; a printer that is on connects again there",
            "ui.printers.address name=\"3287\" host=localhost port=3270",
            new[]
            {
                new CommandParameter("name", CommandParameterType.String, required: true, defaultValue: null,
                    "the printer connection's name, as ui.printers.list gives it"),
                new CommandParameter("host", CommandParameterType.String, required: true, defaultValue: null,
                    "the host name or address"),
                new CommandParameter("port", CommandParameterType.Int, required: true, defaultValue: null,
                    "the TCP port, 1 to 65535"),
            },
            (h, a) => h.SetPrinterAddressAsync(a.GetString("name") ?? string.Empty, a.GetString("host") ?? string.Empty,
                a.GetInt("port", 0))));

        registry.Register(new UiCommand(host, "ui.tabs.style",
            "Show the tabs on two lines (name, and the connection state under it) or as one-line cards, as the Tab style choice in Settings does; it applies at once and is saved",
            "ui.tabs.style style=card",
            new[]
            {
                new CommandParameter("style", CommandParameterType.String, required: true, defaultValue: null,
                    "twolines or card", allowedValues: new[] { "twolines", "card" }),
            },
            (h, a) => h.SetTabStyleAsync(a.GetString("style") ?? string.Empty)));

        registry.Register(new UiCommand(host, "ui.dialog.list",
            "List the pop-ups open now (questions, confirmations, errors), newest last, with their buttons' words",
            "ui.dialog.list", none, (h, a) => h.ListDialogsAsync()));

        registry.Register(new UiCommand(host, "ui.dialog.press",
            "Press a button of the newest pop-up by its words, as a person would",
            "ui.dialog.press words=\"Don't save\"",
            new[]
            {
                new CommandParameter("words", CommandParameterType.String, required: true, defaultValue: null,
                    "the words on the button, in any case: Save, Don't save, Cancel, Close All, ..."),
            },
            (h, a) => h.PressDialogButtonAsync(a.GetString("words") ?? string.Empty)));

        registry.Register(new UiCommand(host, "ui.window.place",
            "Move and/or resize a window: the main window, a tool window or a popped-out tab",
            "ui.window.place window=main x=100 y=80 width=1200 height=800",
            new[]
            {
                new CommandParameter("window", CommandParameterType.String, required: true, defaultValue: null,
                    "main, a tool name (as ui.tool.open takes) or a popped-out tab's name"),
                new CommandParameter("x", CommandParameterType.Int, required: false, defaultValue: null,
                    "New left edge in screen pixels; kept when left out"),
                new CommandParameter("y", CommandParameterType.Int, required: false, defaultValue: null,
                    "New top edge in screen pixels; kept when left out"),
                new CommandParameter("width", CommandParameterType.Int, required: false, defaultValue: null,
                    "New width; kept when left out; never below the window's minimum"),
                new CommandParameter("height", CommandParameterType.Int, required: false, defaultValue: null,
                    "New height; kept when left out; never below the window's minimum"),
            },
            (h, a) => h.PlaceWindowAsync((a.GetString("window") ?? string.Empty),
                Optional(a, "x"), Optional(a, "y"), Optional(a, "width"), Optional(a, "height"))));

        registry.Register(new UiCommand(host, "ui.tool.open",
            "Open a tool window, or bring the open one to the front",
            "ui.tool.open tool=log",
            new[]
            {
                new CommandParameter("tool", CommandParameterType.String, required: true, defaultValue: null,
                    "Which tool window", allowedValues: ToolNames),
            },
            (h, a) => h.OpenToolAsync((a.GetString("tool") ?? string.Empty))));

        registry.Register(new UiCommand(host, "ui.tool.close",
            "Close a tool window",
            "ui.tool.close tool=log",
            new[]
            {
                new CommandParameter("tool", CommandParameterType.String, required: true, defaultValue: null,
                    "Which tool window", allowedValues: ToolNames),
            },
            (h, a) => h.CloseToolAsync((a.GetString("tool") ?? string.Empty))));

        registry.Register(new UiCommand(host, "ui.tool.dock",
            "Dock a tool window into the main window, beside the terminal, as one unit; opens it first if needed",
            "ui.tool.dock tool=log",
            new[]
            {
                new CommandParameter("tool", CommandParameterType.String, required: true, defaultValue: null,
                    "Which tool window", allowedValues: ToolNames),
            },
            (h, a) => h.DockToolAsync((a.GetString("tool") ?? string.Empty))));

        registry.Register(new UiCommand(host, "ui.tool.undock",
            "Take a docked tool out of the main window into its own window again",
            "ui.tool.undock tool=log",
            new[]
            {
                new CommandParameter("tool", CommandParameterType.String, required: true, defaultValue: null,
                    "Which tool window", allowedValues: ToolNames),
            },
            (h, a) => h.UndockToolAsync((a.GetString("tool") ?? string.Empty))));

        registry.Register(new UiCommand(host, "ui.keyboard.capture",
            "Give the keyboard to the active terminal, as clicking it does: every key then goes to the host",
            "ui.keyboard.capture", none, (h, a) => h.SetKeyboardCaptureAsync(true)));

        registry.Register(new UiCommand(host, "ui.keyboard.attach",
            "Hook the virtual keyboard window back on under the main window, so it moves with it, as its attach button does",
            "ui.keyboard.attach", none, (h, a) => h.AttachVirtualKeyboardAsync()));

        registry.Register(new UiCommand(host, "ui.keyboard.release",
            "Give the keyboard back to RetroTerm, as the release key does: menus and shortcuts work again",
            "ui.keyboard.release", none, (h, a) => h.SetKeyboardCaptureAsync(false)));

        registry.Register(new UiCommand(host, "ui.settings.open",
            "Open the Settings tab (Edit, Preferences), or bring it to the front",
            "ui.settings.open section=About",
            new[]
            {
                new CommandParameter("section", CommandParameterType.String, required: false, defaultValue: null,
                    "the section to show: Appearance, Kermit, MCP, Recording, Printing, Emulators or About; left out, the one shown last"),
            },
            (h, a) =>
            {
                string? section = a.GetString("section");
                return string.IsNullOrEmpty(section) ? h.SettingsAsync("open") : h.OpenSettingsSectionAsync(section);
            }));

        registry.Register(new UiCommand(host, "ui.settings.save",
            "Press Save on the Settings tab: write every change and close the tab",
            "ui.settings.save", none, (h, a) => h.SettingsAsync("save")));

        registry.Register(new UiCommand(host, "ui.settings.cancel",
            "Press Cancel on the Settings tab: throw the changes away and close the tab",
            "ui.settings.cancel", none, (h, a) => h.SettingsAsync("cancel")));

        registry.Register(new UiCommand(host, "ui.sidepanel",
            "Show the side panel of connections open, as a narrow strip of icons, or hidden, as View, Side panel and Ctrl+B do",
            "ui.sidepanel state=narrow",
            new[]
            {
                new CommandParameter("state", CommandParameterType.String, required: true, defaultValue: null,
                    "open, narrow, hidden, or next for the next of the three", allowedValues: SidePanelStates),
            },
            (h, a) => h.SidePanelAsync((a.GetString("state") ?? string.Empty))));

        registry.Register(new UiCommand(host, "ui.connection.open",
            "Open a saved connection by name, as a click on it in the side panel does: bring its open tab to the front, or connect it in a new tab",
            "ui.connection.open name=\"ND-lab\"",
            new[]
            {
                new CommandParameter("name", CommandParameterType.String, required: true, defaultValue: null,
                    "The saved connection's name (CONNLIST shows them)"),
            },
            (h, a) => h.OpenSavedConnectionAsync(a.GetString("name") ?? string.Empty)));

        registry.Register(new UiCommand(host, "ui.connection.another",
            "Open another session of a saved connection in a new tab, also when one is already open, as the side panel row's right-click menu does",
            "ui.connection.another name=\"ND-lab\"",
            new[]
            {
                new CommandParameter("name", CommandParameterType.String, required: true, defaultValue: null,
                    "The saved connection's name (CONNLIST shows them)"),
            },
            (h, a) => h.OpenAnotherConnectionAsync(a.GetString("name") ?? string.Empty)));

        registry.Register(new UiCommand(host, "ui.connection.edit",
            "Open Manage Connections with a saved connection chosen, as the side panel row's Edit settings... does",
            "ui.connection.edit name=\"ND-lab\"",
            new[]
            {
                new CommandParameter("name", CommandParameterType.String, required: true, defaultValue: null,
                    "The saved connection's name (CONNLIST shows them)"),
            },
            (h, a) => h.EditSavedConnectionAsync(a.GetString("name") ?? string.Empty)));
    }

    private static int? Optional(CommandArgs args, string name)
    {
        return args.Contains(name) ? args.GetInt(name, 0) : null;
    }

    /// <summary>
    /// Formats a window's place for an answer: "x,y width x height".
    /// </summary>
    /// <param name="x">
    /// Left edge.
    /// </param>
    /// <param name="y">
    /// Top edge.
    /// </param>
    /// <param name="width">
    /// Width.
    /// </param>
    /// <param name="height">
    /// Height.
    /// </param>
    /// <returns>
    /// The text.
    /// </returns>
    public static string Place(int x, int y, double width, double height)
    {
        return x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture) + " "
            + ((int)width).ToString(CultureInfo.InvariantCulture) + "x" + ((int)height).ToString(CultureInfo.InvariantCulture);
    }
}
