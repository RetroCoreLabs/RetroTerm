//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroTerm.Desktop;
using RetroTerm.Desktop.Themes;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// A test run never touches the user's real RetroTerm: its windows read the run's own
/// preferences (TestApp.PreferencesFile), where MCP is off, so no test window starts the MCP
/// server on the real port 5715. Until 2 December 2026 every test window did, and the pictures
/// showed "MCP server failed to start ... 5715: address already in use" while the user's
/// RetroTerm had the port.
/// </summary>
[Collection("Avalonia")]
public sealed class TestWindowsLeaveTheRealMcpPortAloneTests
{
    [AvaloniaFact]
    public async Task ATestWindowDoesNotStartTheMcpServer()
    {
        Assert.Equal(TestApp.PreferencesFile, ThemeManager.PreferencesPathForTesting);
        Assert.False(ThemeManager.Instance.McpEnabled, "the test run reads preferences with MCP on");

        var window = new MainWindow { Width = 1000, Height = 600 };
        try
        {
            window.Show();
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();

            Assert.Null(window.McpUrlForTesting);
            Assert.Equal("MCP off", window.FindControl<TextBlock>("McpStatusText")!.Text);
        }
        finally
        {
            window.Close();
        }
    }
}
