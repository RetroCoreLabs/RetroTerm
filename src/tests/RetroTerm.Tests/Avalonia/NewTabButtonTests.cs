//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;

using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;

using RetroTerm.Desktop;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The + at the end of the tab strip opens Quick Connect, as Connection, Quick Connect and
/// Ctrl+Shift+N do; a tab appears only once the user connects (Ronny, 2 December 2026: it used to
/// open an empty VT100 tab with the welcome text).
/// </summary>
[Collection("Avalonia")]
public sealed class NewTabButtonTests
{
    [AvaloniaFact]
    public async Task ThePlusOpensQuickConnectAndNoTab()
    {
        var window = new MainWindow { Width = 1000, Height = 600 };
        window.Show();
        try
        {
            Dispatcher.UIThread.RunJobs();
            // The strip's own new-tab button (RetroFrame PageTabs, 4 December 2026).
            Button plus = window.FindControlForTesting<Button>("TabNew")!;
            Assert.True(plus.IsVisible, "the + is hidden");
            Assert.Equal("Quick connect (Ctrl+Shift+N)", ToolTip.GetTip(plus));
            int tabs = window.TabCountForTesting;

            plus.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();

            Assert.NotNull(window.LastQuickConnectDialogForTesting);
            Assert.True(window.LastQuickConnectDialogForTesting!.IsVisible, "Quick Connect is not shown");
            Assert.Equal(tabs, window.TabCountForTesting);

            // Cancelled: still no new tab.
            window.LastQuickConnectDialogForTesting.Close();
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(tabs, window.TabCountForTesting);
        }
        finally
        {
            window.Close();
        }
    }
}
