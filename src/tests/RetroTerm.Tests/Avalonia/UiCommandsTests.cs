//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroTerm.Core.Commands;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The ui.* commands (UI style guide section 13), run through the main window's own command
/// registry, which is the one the MCP server and the menu items use. Until 2 December 2026 the
/// MCP server could not switch a tab, pop one out, change the theme, move a window, open a tool
/// window or say which were open.
/// </summary>
[Collection("Avalonia")]
public sealed class UiCommandsTests
{
    [AvaloniaFact]
    public async Task AToolOpensOnceShowsInTheStateAndCloses()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            CommandResult opened = await window.RunUiCommandAsync("ui.tool.open", "tool", "log");
            Assert.True(opened.Success, opened.Error);
            CommandResult again = await window.RunUiCommandAsync("ui.tool.open", "tool", "log");
            Assert.True(again.Success, again.Error);
            Assert.Equal(1, CountOwned<LogViewerWindow>(window));

            CommandResult state = await window.RunUiCommandAsync("ui.state");
            Assert.Contains("tool log: ", state.Output, StringComparison.Ordinal);

            CommandResult closed = await window.RunUiCommandAsync("ui.tool.close", "tool", "log");
            Assert.True(closed.Success, closed.Error);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(0, CountOwned<LogViewerWindow>(window));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheScriptEditorOpensOnlyOnce()
    {
        // The script editor, script console and MCP log opened a new copy on every click.
        var window = new MainWindow();
        window.Show();
        try
        {
            await window.RunUiCommandAsync("ui.tool.open", "tool", "script-editor");
            await window.RunUiCommandAsync("ui.tool.open", "tool", "script-editor");
            Assert.Equal(1, CountOwned<ScriptEditorWindow>(window));
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TabsSwitchByNumberNameAndNext()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            window.AddTabForTesting("alpha:23");
            window.AddTabForTesting("beta:23");

            CommandResult first = await window.RunUiCommandAsync("ui.tab.switch", "tab", "1");
            Assert.True(first.Success, first.Error);
            CommandResult next = await window.RunUiCommandAsync("ui.tab.switch", "tab", "next");
            Assert.True(next.Success, next.Error);
            CommandResult state = await window.RunUiCommandAsync("ui.state");
            Assert.Contains("tab 2: ", state.Output, StringComparison.Ordinal);
            Assert.Contains("(active)", state.Output, StringComparison.Ordinal);

            CommandResult missing = await window.RunUiCommandAsync("ui.tab.switch", "tab", "99");
            Assert.False(missing.Success);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheThemeChangesAndAWrongNameIsRefused()
    {
        ThemeDefinition before = ThemeManager.Instance.CurrentTheme;
        string file = Path.Combine(Path.GetTempPath(), "RetroTermUiTheme-" + Guid.NewGuid().ToString("N") + ".txt");
        ThemeManager.PreferencesPathForTesting = file;
        var window = new MainWindow();
        window.Show();
        try
        {
            CommandResult set = await window.RunUiCommandAsync("ui.theme.set", "theme", "light");
            Assert.True(set.Success, set.Error);
            Assert.Equal("Light", ThemeManager.Instance.CurrentTheme.DisplayName);

            CommandResult wrong = await window.RunUiCommandAsync("ui.theme.set", "theme", "Purple");
            Assert.False(wrong.Success);
            Assert.Contains("Dark", wrong.Error, StringComparison.Ordinal);
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(before, persist: false);
            ThemeManager.PreferencesPathForTesting = RetroTerm.Tests.Avalonia.TestApp.PreferencesFile;
            window.Close();
            if (File.Exists(file))
                File.Delete(file);
        }
    }

    [AvaloniaFact]
    public async Task AWindowIsPlacedButNeverBelowItsMinimum()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            CommandResult placed = await window.RunUiCommandAsync("ui.window.place", "window", "main");
            Assert.True(placed.Success, placed.Error);

            var args = new CommandArgs();
            args.Set("window", "main");
            args.Set("width", "100");
            args.Set("height", "900");
            CommandResult small = await RunAsync(window, "ui.window.place", args);
            Assert.True(small.Success, small.Error);
            Assert.Equal(window.MinWidth, window.Width);
            Assert.Equal(900, window.Height);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheKeyboardIsCapturedAndReleasedByCommand()
    {
        var window = new MainWindow();
        window.Show();
        try
        {
            var tab = window.AddTabForTesting("alpha:23");
            window.SelectTabForTesting(tab);
            Dispatcher.UIThread.RunJobs();
            CommandResult captured = await window.RunUiCommandAsync("ui.keyboard.capture");
            Assert.True(captured.Success, captured.Error);
            Assert.True(window.IsKeyboardCaptured);

            CommandResult released = await window.RunUiCommandAsync("ui.keyboard.release");
            Assert.True(released.Success, released.Error);
            Assert.False(window.IsKeyboardCaptured);
        }
        finally
        {
            window.Close();
        }
    }

    private static Task<CommandResult> RunAsync(MainWindow window, string name, CommandArgs args)
    {
        return window.CommandRegistryForTesting.ExecuteAsync(name, null, args);
    }

    private static int CountOwned<T>(Window main)
        where T : Window
    {
        int n = 0;
        for (int i = 0; i < main.OwnedWindows.Count; i++)
        {
            if (main.OwnedWindows[i] is T)
                n++;
        }

        return n;
    }
}
