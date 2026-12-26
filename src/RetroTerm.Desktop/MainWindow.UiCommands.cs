//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;

namespace RetroTerm.Desktop;

/// <summary>
/// The desktop behind the <c>ui.*</c> commands (UI style guide section 13). The menu items, the
/// shortcuts and the MCP server all go through the same commands in the registry, so what a
/// click does and what an MCP client can do cannot drift apart.
/// </summary>
public partial class MainWindow
{
    /// <summary>
    /// Runs a ui command through the registry, as the MCP server does, and puts a refusal in the
    /// status bar so a click that did nothing says why.
    /// </summary>
    /// <param name="name">
    /// The command, for example ui.tool.open.
    /// </param>
    /// <param name="key">
    /// Its one argument's name, or null for none.
    /// </param>
    /// <param name="value">
    /// That argument's value.
    /// </param>
    private async void RunUiCommand(string name, string? key = null, string? value = null)
    {
        await RunUiCommandShowingErrorAsync(name, key, value);
    }

    /// <summary>
    /// Runs a ui command as a click does: a refusal goes to the red error strip (UI style guide
    /// section 7), so a click that did nothing says why.
    /// </summary>
    /// <param name="name">
    /// The command.
    /// </param>
    /// <param name="key">
    /// Its one argument's name, or null for none.
    /// </param>
    /// <param name="value">
    /// That argument's value.
    /// </param>
    /// <returns>
    /// The command's answer.
    /// </returns>
    internal async Task<CommandResult> RunUiCommandShowingErrorAsync(string name, string? key = null, string? value = null)
    {
        CommandResult result = await RunUiCommandAsync(name, key, value);
        if (!result.Success)
        {
            ShowError(result.Error ?? "the command failed");
        }

        return result;
    }

    /// <summary>
    /// Runs a ui command through the registry and hands back its answer.
    /// </summary>
    /// <param name="name">
    /// The command.
    /// </param>
    /// <param name="key">
    /// Its one argument's name, or null for none.
    /// </param>
    /// <param name="value">
    /// That argument's value.
    /// </param>
    /// <returns>
    /// The command's answer.
    /// </returns>
    internal Task<CommandResult> RunUiCommandAsync(string name, string? key = null, string? value = null)
    {
        var args = new CommandArgs();
        if (key != null)
        {
            args.Set(key, value ?? string.Empty);
        }

        return GetOrCreateCommandRegistry().ExecuteAsync(name, null, args);
    }

    /// <summary>
    /// Runs a ui command with any number of arguments through the window's command registry, as
    /// an MCP client runs it.
    /// </summary>
    /// <param name="name">
    /// The command's name.
    /// </param>
    /// <param name="args">
    /// Its arguments.
    /// </param>
    /// <returns>
    /// The command's answer.
    /// </returns>
    internal Task<CommandResult> RunUiCommandAsync(string name, CommandArgs args)
    {
        return GetOrCreateCommandRegistry().ExecuteAsync(name, null, args);
    }

    /// <summary>
    /// Runs a session command (ZOOM, CONNECT and the rest) on a tab through the window's command
    /// registry, the same command a script or an MCP client runs: one behaviour, one place.
    /// </summary>
    /// <param name="tab">
    /// The tab whose session the command works on.
    /// </param>
    /// <param name="name">
    /// The command's name.
    /// </param>
    /// <param name="key">
    /// One argument's name, or null for none.
    /// </param>
    /// <param name="value">
    /// That argument's value.
    /// </param>
    /// <returns>
    /// The command's result.
    /// </returns>
    internal Task<CommandResult> RunSessionCommandAsync(TabSession tab, string name, string? key = null, string? value = null)
    {
        var args = new CommandArgs();
        if (key != null)
        {
            args.Set(key, value ?? string.Empty);
        }

        return GetOrCreateCommandRegistry().ExecuteAsync(name, tab.Session, args);
    }

    /// <summary>
    /// Gets the window's command registry, the one the MCP server and the script editor use.
    /// </summary>
    internal CommandRegistry CommandRegistryForTesting => GetOrCreateCommandRegistry();

    // Runs on the UI thread: at once when already there (a menu click), otherwise queued to it
    // (an MCP call), so the screen changes live either way.
    // OnUiThread for work that awaits (a printer switched on connects first).
    private static async Task<CommandResult> OnUiThreadAsync(Func<Task<CommandResult>> work)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            return await work();
        }

        return await Dispatcher.UIThread.InvokeAsync(work);
    }

    private static async Task<CommandResult> OnUiThread(Func<CommandResult> work)
    {
        if (Dispatcher.UIThread.CheckAccess())
        {
            return work();
        }

        return await Dispatcher.UIThread.InvokeAsync(work);
    }

    /// <summary>
    /// Opens a tool window by its ui.tool name, or brings the open one to the front.
    /// </summary>
    /// <param name="tool">
    /// The name.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    private CommandResult OpenTool(string tool)
    {
        // A docked tool is open already: bring it to the front of the dock.
        if (IsToolDocked(tool))
        {
            if (tool == "keyboard-reference") OpenKeyboardReference();
            return DockTool(tool);
        }

        // The keyboard reference is rebuilt for the active tab even when it is open, so it goes
        // through its own opener below.
        Window? open = FindToolWindow(tool);
        if (open != null && tool != "keyboard-reference")
        {
            if (open.WindowState == WindowState.Minimized)
                open.WindowState = WindowState.Normal;
            open.Activate();
            return CommandResult.Ok(tool + " is open");
        }

        switch (tool)
        {
            case "log": ShowToolWindow("log", () => new Views.LogViewerWindow()); break;
            case "protocol-monitor": ShowToolWindow("protocol-monitor", () => new Views.ProtocolMonitorWindow()); break;
            case "gateway-debug": OpenGatewayDebug(); break;
            case "gateway-statistics": OpenGatewayStatistics(); break;
            case "printed-files": OpenPrintedFiles(); break;
            case "printers": OpenPrinters(); break;
            case "keyboard-reference": OpenKeyboardReference(); break;
            case "virtual-keyboard": ToggleVirtualKeyboard(); break;
            case "kermit-debug": OpenKermitDebug(); break;
            case "opcom-debug": OpenOpcomDebug(); break;
            case "mcp-log": ShowToolWindow("mcp-log", () => new Views.McpLogWindow(_mcpServer?.Url)); break;
            case "script-editor": OpenScriptEditor(); break;
            case "script-console": OpenScriptConsole(); break;
            default: return CommandResult.Fail("no tool called " + tool + "; ui.tool.open lists them");
        }

        Window? opened = FindToolWindow(tool);
        if (opened != null)
        {
            // The Dock into main button (UI style guide section 5).
            AttachToolFrame(tool, opened);
            return CommandResult.Ok(tool + " is open");
        }

        // The ones that need something first, saying what.
        return tool switch
        {
            "gateway-debug" or "gateway-statistics" => CommandResult.Fail(tool + " needs the gateway: switch it on in Preferences, Emulators"),
            "opcom-debug" => CommandResult.Fail("opcom-debug needs an active tab"),
            _ => CommandResult.Fail(tool + " did not open"),
        };
    }

    /// <summary>
    /// Closes a tool window by its ui.tool name.
    /// </summary>
    /// <param name="tool">
    /// The name.
    /// </param>
    /// <returns>
    /// What happened.
    /// </returns>
    private CommandResult CloseTool(string tool)
    {
        Window? open = FindToolWindow(tool);
        if (open == null)
        {
            return CommandResult.Ok(tool + " is not open");
        }

        if (IsToolDocked(tool))
        {
            CloseDockedTool(tool);
            return CommandResult.Ok(tool + " is closed");
        }

        // The keyboard window is hidden and kept, as its menu item does.
        if (tool == "virtual-keyboard")
            ToggleVirtualKeyboard();
        else
            open.Close();
        return CommandResult.Ok(tool + " is closed");
    }

    /// <summary>
    /// The open window of a tool, by its ui.tool name.
    /// </summary>
    /// <param name="tool">
    /// The name.
    /// </param>
    /// <returns>
    /// The window, or null when it is not open.
    /// </returns>
    internal Window? FindToolWindow(string tool)
    {
        if (_toolWindows.TryGetValue(tool, out Window? kept))
            return kept;

        return tool switch
        {
            "keyboard-reference" => _keyboardReferenceWindow,
            "kermit-debug" => IsToolWindowOpen(_kermitDebugWindow) ? _kermitDebugWindow : null,
            "opcom-debug" => IsToolWindowOpen(_opcomDebugWindow) ? _opcomDebugWindow : null,
            "virtual-keyboard" => IsToolWindowOpen(_virtualKeyboardWindow) ? _virtualKeyboardWindow : null,
            _ => null,
        };
    }

    // A tab by "next", "previous", its number from 1 or its title.
    private TabSession? FindTab(string tab)
    {
        if (_tabs.Count == 0)
            return null;

        int at = _activeTab == null ? 0 : _tabs.IndexOf(_activeTab);
        if (string.Equals(tab, "next", StringComparison.OrdinalIgnoreCase))
            return _tabs[(at + 1) % _tabs.Count];
        if (string.Equals(tab, "previous", StringComparison.OrdinalIgnoreCase))
            return _tabs[at <= 0 ? _tabs.Count - 1 : at - 1];
        if (int.TryParse(tab, NumberStyles.Integer, CultureInfo.InvariantCulture, out int number))
            return number >= 1 && number <= _tabs.Count ? _tabs[number - 1] : null;

        for (int i = 0; i < _tabs.Count; i++)
        {
            if (string.Equals(_tabs[i].Title, tab, StringComparison.OrdinalIgnoreCase))
                return _tabs[i];
        }

        return null;
    }

    private Window? FindPlaceableWindow(string window)
    {
        if (string.Equals(window, "main", StringComparison.OrdinalIgnoreCase))
            return this;

        Window? tool = FindToolWindow(window);
        if (tool != null)
            return tool;

        for (int i = 0; i < _popoutWindows.Count; i++)
        {
            if (string.Equals(_popoutWindows[i].Title, window, StringComparison.OrdinalIgnoreCase))
                return _popoutWindows[i];
        }

        return null;
    }

    private static string PlaceOf(Window window)
    {
        return UiCommands.Place(window.Position.X, window.Position.Y, window.Bounds.Width, window.Bounds.Height);
    }

    private CommandResult Describe()
    {
        var text = new StringBuilder();
        text.Append("main window: ").Append(PlaceOf(this)).Append(' ').Append(WindowState).Append('\n');
        for (int i = 0; i < _tabs.Count; i++)
        {
            text.Append("tab ").Append((i + 1).ToString(CultureInfo.InvariantCulture)).Append(": ").Append(_tabs[i].Title);
            if (_tabs[i] == _activeTab)
                text.Append(" (active)");
            text.Append('\n');
        }

        for (int i = 0; i < _popoutWindows.Count; i++)
        {
            text.Append("popped out: ").Append(_popoutWindows[i].Title).Append(' ').Append(PlaceOf(_popoutWindows[i])).Append('\n');
        }

        for (int i = 0; i < UiCommands.ToolNames.Count; i++)
        {
            Window? tool = FindToolWindow(UiCommands.ToolNames[i]);
            if (tool != null)
                text.Append("tool ").Append(UiCommands.ToolNames[i]).Append(": ").Append(IsToolDocked(UiCommands.ToolNames[i]) ? "docked in the main window" : PlaceOf(tool)).Append('\n');
        }

        text.Append("theme: ").Append(ThemeManager.Instance.CurrentTheme.DisplayName).Append('\n');
        text.Append("keyboard: ").Append(IsKeyboardCaptured ? "captured by the terminal" : "RetroTerm")
            .Append(", release key ").Append(NameOf(ThemeManager.Instance.KeyboardReleaseKey));
        return CommandResult.Ok(text.ToString());
    }

    /// <summary>
    /// The bottom row's Settings gear (RetroFrame AppFrame.SettingsCommand): it runs
    /// ui.settings.open, the same command as Edit, Preferences and the MCP server.
    /// </summary>
    private sealed class SettingsGearCommand : System.Windows.Input.ICommand
    {
        private readonly MainWindow _window;

        public SettingsGearCommand(MainWindow window)
        {
            _window = window;
        }

        // Always available, so the event is never raised.
        public event EventHandler? CanExecuteChanged
        {
            add { }
            remove { }
        }

        public bool CanExecute(object? parameter) => true;

        public void Execute(object? parameter) => _window.RunUiCommand("ui.settings.open");
    }

    /// <summary>
    /// The <see cref="IUiHost"/> the ui commands call. Each call is done on the UI thread.
    /// </summary>
    private sealed class UiHost : IUiHost
    {
        private readonly MainWindow _window;

        public UiHost(MainWindow window)
        {
            _window = window;
        }

        public Task<CommandResult> DescribeAsync() => OnUiThread(_window.Describe);

        public Task<CommandResult> SwitchTabAsync(string tab) => OnUiThread(() =>
        {
            TabSession? found = _window.FindTab(tab);
            if (found == null)
                return CommandResult.Fail("no tab " + tab + "; ui.state lists them");
            _window.SelectTab(found);
            return CommandResult.Ok("active tab: " + found.Title);
        });

        public Task<CommandResult> PopOutAsync(string? tab) => OnUiThread(() =>
        {
            TabSession? found = string.IsNullOrEmpty(tab) ? _window._activeTab : _window.FindTab(tab);
            if (found == null)
                return CommandResult.Fail("no tab " + (tab ?? "active") + "; ui.state lists them");
            _window.PopOutTab(found);
            return CommandResult.Ok("popped out: " + found.Title);
        });

        public Task<CommandResult> TektronixWindowAsync(string? tab, bool open) => OnUiThread(() =>
                {
                    TabSession? found = string.IsNullOrEmpty(tab) ? _window._activeTab : _window.FindTab(tab);
                    if (found == null)
                        return CommandResult.Fail("no tab " + (tab ?? "active") + "; ui.state lists them");
                    if (!found.Session.Emulator.TektronixHasOwnWindow)
                        return CommandResult.Fail(found.Title + " has no Tektronix window: only an XTERM tab that has entered Tektronix mode (CSI ? 38 h) has one");
                    if (open)
                    {
                        _window.ShowTektronixWindow(found);
                        return CommandResult.Ok("Tektronix window open: " + found.Title);
                    }

                    _window.TektronixWindowOf(found)?.Close();
                    return CommandResult.Ok("Tektronix window closed: " + found.Title);
                });

        public Task<CommandResult> PutBackAsync(string? tab) => OnUiThread(() => _window.PutBack(tab));

        public Task<CommandResult> SetThemeAsync(string theme) => OnUiThread(() =>
        {
            var names = new StringBuilder();
            // Every theme the theme picker offers, the user's own included: RetroFrame's list.
            var themes = RetroFrame.Avalonia.Themes.ThemeManager.Instance.Themes;
            for (int i = 0; i < themes.Count; i++)
            {
                RetroFrame.Avalonia.Themes.ThemeDefinition t = themes[i];
                if (string.Equals(t.DisplayName, theme, StringComparison.OrdinalIgnoreCase))
                {
                    ThemeManager.Instance.ApplyTheme(BuiltInThemes.FindByFrameId(t.Id)!);
                    return CommandResult.Ok("theme: " + t.DisplayName);
                }

                if (i > 0) names.Append(", ");
                names.Append(t.DisplayName);
            }

            return CommandResult.Fail("no theme called " + theme + "; there are " + names);
        });

        public Task<CommandResult> SetThemeModeAsync(string mode) => OnUiThread(() =>
        {
            RetroFrame.Avalonia.Themes.ThemeMode chosen;
            switch (mode.ToLowerInvariant())
            {
                case "light": chosen = RetroFrame.Avalonia.Themes.ThemeMode.Light; break;
                case "dark": chosen = RetroFrame.Avalonia.Themes.ThemeMode.Dark; break;
                case "windows": chosen = RetroFrame.Avalonia.Themes.ThemeMode.FollowWindows; break;
                default: return CommandResult.Fail("no theme mode " + mode + "; there are light, dark and windows");
            }

            // RetroFrame keeps and saves the mode and puts the theme on screen; RetroTerm's
            // colours follow it (ThemeManager.OnFrameApplied).
            RetroFrame.Avalonia.Themes.ThemeManager.Instance.SetMode(chosen);
            return CommandResult.Ok("theme mode: " + mode.ToLowerInvariant());
        });

        public Task<CommandResult> SetColouredIconsAsync(bool coloured) => OnUiThread(() =>
        {
            // RetroFrame keeps and saves the setting and redraws the icons; the Coloured icons
            // box follows it.
            RetroFrame.Avalonia.Themes.ThemeManager.Instance.SetColouredIcons(coloured);
            return CommandResult.Ok(coloured ? "icons: coloured" : "icons: text colour");
        });

        public Task<CommandResult> ListPrintersAsync() => OnUiThread(() =>
        {
            List<HostConfiguration> printers = PrinterConnections.Printers(_window._configManager.Configurations);
            if (printers.Count == 0)
            {
                return CommandResult.Ok("no printer connections are saved");
            }

            var text = new StringBuilder(printers.Count * 64);
            for (int i = 0; i < printers.Count; i++)
            {
                HostConfiguration printer = printers[i];
                PrinterStatus status = _window.Printers.StatusOf(printer);
                if (i > 0) text.Append('\n');
                text.Append(printer.Name).Append(": ").Append(PrinterConnections.IsOn(printer) ? "on" : "off")
                    .Append(", ").Append(status.State.ToString());
                if (status.Reason.Length > 0) text.Append(" (").Append(status.Reason).Append(')');
                text.Append(", ").Append(printer.Host).Append(':').Append(printer.Port);
            }

            return CommandResult.Ok(text.ToString());
        });

        public Task<CommandResult> ListPrinterJobsAsync() => OnUiThread(() =>
        {
            var problems = new List<string>();
            List<RetroTerm.Core.Terminal.Printing.PrinterJobLogLine> lines = _window.ReadPrinterJobLog(problems);
            var text = new StringBuilder(lines.Count * 80 + 64);
            for (int i = 0; i < lines.Count; i++)
            {
                RetroTerm.Core.Terminal.Printing.PrinterJobRecord job = lines[i].Job;
                if (text.Length > 0) text.Append('\n');
                text.Append(job.LocalTime.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture))
                    .Append(' ').Append(lines[i].Printer)
                    .Append(" job ").Append(job.Number)
                    .Append(", ").Append(job.Pages).Append(job.Pages == 1 ? " page" : " pages")
                    .Append(", ended by ").Append(job.EndedBy)
                    .Append(job.Failed ? ", FAILED: " : ": ").Append(job.Result);
            }

            for (int i = 0; i < problems.Count; i++)
            {
                if (text.Length > 0) text.Append('\n');
                text.Append(problems[i]);
            }

            return CommandResult.Ok(text.Length == 0 ? "no printer jobs are logged" : text.ToString());
        });

        public Task<CommandResult> SwitchPrinterAsync(string name, bool on) => OnUiThreadAsync(async () =>
        {
            HostConfiguration? printer = _window.PrinterNamed(name, out string? error);
            if (printer == null) return CommandResult.Fail(error!);
            await _window.SetPrinterOnAsync(printer, on);
            return CommandResult.Ok(printer.Name + (on ? " switched on: " : " switched off: ")
                + _window.Printers.StatusOf(printer).State);
        });

        public Task<CommandResult> SetPrinterAddressAsync(string name, string host, int port) => OnUiThreadAsync(async () =>
        {
            HostConfiguration? printer = _window.PrinterNamed(name, out string? error);
            if (printer == null) return CommandResult.Fail(error!);
            if (string.IsNullOrWhiteSpace(host)) return CommandResult.Fail("the host address is empty");
            // The same words the Printers window uses for a bad port (PrinterRow.ReadAddress).
            if (port < 1 || port > 65535) return CommandResult.Fail("the port must be a number from 1 to 65535");
            await _window.SetPrinterAddressAsync(printer, host, port);
            return CommandResult.Ok(printer.Name + ": address saved, " + printer.Host + ":" + printer.Port);
        });

        public Task<CommandResult> SetTabStyleAsync(string style) => OnUiThread(() =>
        {
            // RetroFrame keeps and saves the setting; every tab strip that does not set its own
            // look (RetroTerm's does not) and the Tab style choice in Settings follow it.
            RetroFrame.Avalonia.Controls.TabLook look;
            if (string.Equals(style, "twolines", StringComparison.OrdinalIgnoreCase))
                look = RetroFrame.Avalonia.Controls.TabLook.TwoLines;
            else if (string.Equals(style, "card", StringComparison.OrdinalIgnoreCase))
                look = RetroFrame.Avalonia.Controls.TabLook.Card;
            else
                return CommandResult.Fail("style must be twolines or card, not " + style);
            RetroFrame.Avalonia.Themes.ThemeManager.Instance.SetTabLook(look);
            return CommandResult.Ok("tabs: " + style.ToLowerInvariant());
        });

        public Task<CommandResult> PlaceWindowAsync(string window, int? x, int? y, int? width, int? height) => OnUiThread(() =>
        {
            Window? found = _window.FindPlaceableWindow(window);
            if (found == null)
                return CommandResult.Fail("no open window " + window + "; ui.state lists them");

            if (x != null || y != null)
                found.Position = new PixelPoint(x ?? found.Position.X, y ?? found.Position.Y);
            if (width != null)
                found.Width = Math.Max(width.Value, found.MinWidth);
            if (height != null)
                found.Height = Math.Max(height.Value, found.MinHeight);
            return CommandResult.Ok(window + ": " + UiCommands.Place(found.Position.X, found.Position.Y,
                double.IsNaN(found.Width) ? found.Bounds.Width : found.Width,
                double.IsNaN(found.Height) ? found.Bounds.Height : found.Height));
        });

        public Task<CommandResult> OpenToolAsync(string tool) => OnUiThread(() => _window.OpenTool(tool));

        public Task<CommandResult> CloseToolAsync(string tool) => OnUiThread(() => _window.CloseTool(tool));

        public Task<CommandResult> DockToolAsync(string tool) => OnUiThread(() => _window.DockTool(tool));

        public Task<CommandResult> UndockToolAsync(string tool) => OnUiThread(() => _window.UndockTool(tool));

        public Task<CommandResult> SetKeyboardCaptureAsync(bool capture) => OnUiThread(() =>
        {
            if (capture)
            {
                return _window.CaptureKeyboard()
                    ? CommandResult.Ok("keyboard: captured by the terminal")
                    : CommandResult.Fail("there is no tab to give the keyboard to");
            }

            _window.ReleaseKeyboard();
            return CommandResult.Ok("keyboard: RetroTerm");
        });

        public Task<CommandResult> AttachVirtualKeyboardAsync() => OnUiThread(() => _window.AttachKeyboard());

        public Task<CommandResult> SettingsAsync(string action) => OnUiThread(() => _window.RunSettings(action));

        public Task<CommandResult> OpenSettingsSectionAsync(string section) => OnUiThread(() => _window.OpenSettingsSection(section));

        // RetroFrame keeps the pop-ups it shows (Dialogs.Open); every question, confirmation and
        // error in RetroTerm is one of them (UI style guide sections 7 and 13).
        public Task<CommandResult> ListDialogsAsync() => OnUiThread(() =>
        {
            IReadOnlyList<RetroFrame.Avalonia.Controls.DialogWindow> open = RetroFrame.Avalonia.Controls.Dialogs.Open;
            if (open.Count == 0) return CommandResult.Ok("no pop-up is open");
            var text = new System.Text.StringBuilder();
            for (int i = 0; i < open.Count; i++)
            {
                if (i > 0) text.Append('\n');
                text.Append(open[i].Heading).Append(':');
                IReadOnlyList<string> words = open[i].ButtonWords;
                for (int w = 0; w < words.Count; w++) text.Append(" [").Append(words[w]).Append(']');
            }

            return CommandResult.Ok(text.ToString());
        });

        public Task<CommandResult> PressDialogButtonAsync(string words) => OnUiThread(() =>
        {
            IReadOnlyList<RetroFrame.Avalonia.Controls.DialogWindow> open = RetroFrame.Avalonia.Controls.Dialogs.Open;
            if (open.Count == 0) return CommandResult.Fail("no pop-up is open");
            RetroFrame.Avalonia.Controls.DialogWindow newest = open[open.Count - 1];
            IReadOnlyList<string> there = newest.ButtonWords;
            for (int w = 0; w < there.Count; w++)
            {
                if (string.Equals(there[w], words, StringComparison.OrdinalIgnoreCase))
                {
                    return newest.Press(there[w])
                        ? CommandResult.Ok("pressed " + there[w])
                        : CommandResult.Fail(there[w] + " cannot be pressed yet");
                }
            }

            var list = new System.Text.StringBuilder();
            for (int w = 0; w < there.Count; w++) list.Append(w == 0 ? string.Empty : ", ").Append(there[w]);
            return CommandResult.Fail("the pop-up \"" + newest.Heading + "\" has no button " + words + "; it has " + list);
        });

        public Task<CommandResult> SidePanelAsync(string state) => OnUiThread(() => _window.SetSidePanel(state));

        public async Task<CommandResult> OpenSavedConnectionAsync(string name)
        {
            // The connect itself is asynchronous, so this one cannot use OnUiThread.
            if (Dispatcher.UIThread.CheckAccess())
            {
                return await _window.OpenSavedConnectionAsync(name);
            }

            return await Dispatcher.UIThread.InvokeAsync(() => _window.OpenSavedConnectionAsync(name));
        }

        public async Task<CommandResult> OpenAnotherConnectionAsync(string name)
        {
            // Asynchronous for the same reason as OpenSavedConnectionAsync.
            if (Dispatcher.UIThread.CheckAccess())
            {
                return await _window.OpenAnotherConnectionAsync(name);
            }

            return await Dispatcher.UIThread.InvokeAsync(() => _window.OpenAnotherConnectionAsync(name));
        }

        public async Task<CommandResult> EditSavedConnectionAsync(string name)
        {
            if (Dispatcher.UIThread.CheckAccess())
            {
                return await _window.EditSavedConnectionAsync(name);
            }

            return await Dispatcher.UIThread.InvokeAsync(() => _window.EditSavedConnectionAsync(name));
        }
    }
}
