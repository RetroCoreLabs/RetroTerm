//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading.Tasks;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Input;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;

using RetroTerm.Desktop;
using RetroTerm.Desktop.Models;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The zoom dropdown in the bottom row zooms the terminal in front, and follows Ctrl+plus and
/// Ctrl+minus (Ronny, 2 December 2026: picking a percentage did nothing in the release build).
/// </summary>
[Collection("Avalonia")]
public sealed class ZoomDropdownTests
{
    [AvaloniaFact]
    public async Task PickingAPercentageZoomsTheTerminalAndTheKeysMoveTheDropdown()
    {
        var window = new MainWindow { Width = 1100, Height = 600 };
        window.Show();
        try
        {
            TabSession tab = window.AddTabForTesting("d100:9010", "TDV2200");
            await tab.Session.ConnectAsync(new InMemoryConnection());
            window.SelectTabForTesting(tab);
            Dispatcher.UIThread.RunJobs();

            // The dropdown the person sees: the one in the frame's bottom row.
            ComboBox zoom = Assert.IsType<ComboBox>(TitleRowTests.FindNamed(window, "ZoomSelector"));
            int at150 = -1;
            for (int i = 0; i < zoom.ItemCount; i++)
            {
                if (Equals(zoom.Items[i], "150%")) at150 = i;
            }

            Assert.True(at150 >= 0, "150% is not offered");

            // As in the real app: the terminal holds the keyboard ("Keys: terminal").
            Assert.True(window.CaptureKeyboard());
            Dispatcher.UIThread.RunJobs();

            // Pick it as a person does: click the dropdown, then click 150% in the list.
            Point centre = zoom.TranslatePoint(new Point(zoom.Bounds.Width / 2, zoom.Bounds.Height / 2), window)!.Value;
            window.MouseDown(centre, MouseButton.Left);
            window.MouseUp(centre, MouseButton.Left);
            Dispatcher.UIThread.RunJobs();
            Assert.True(zoom.IsDropDownOpen, "clicking the dropdown did not open it");
            Control item = Assert.IsAssignableFrom<Control>(zoom.ContainerFromIndex(at150));
            TopLevel popup = Assert.IsAssignableFrom<TopLevel>(TopLevel.GetTopLevel(item));
            Point onItem = item.TranslatePoint(new Point(item.Bounds.Width / 2, item.Bounds.Height / 2), popup)!.Value;
            popup.MouseDown(onItem, MouseButton.Left);
            popup.MouseUp(onItem, MouseButton.Left);
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("150%", zoom.SelectedItem);
            Assert.Equal(150, tab.Control.ZoomPercent);
            using (RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, "zoom-dropdown-150", saveZoom: 1)!)
                Assert.NotNull(shot);

            // One step up the ladder by command, as Ctrl+plus does: the dropdown follows.
            var result = await window.RunSessionCommandAsync(tab, "ZOOM", "step", "1");
            Assert.True(result.Success, result.Error);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(tab.Control.ZoomPercent + "%", zoom.SelectedItem);
            Assert.NotEqual(150, tab.Control.ZoomPercent);
        }
        finally
        {
            window.Close();
        }
    }
}
