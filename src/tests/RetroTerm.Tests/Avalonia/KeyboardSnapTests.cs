//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using RetroFrame.Avalonia.Controls;
using RetroTerm.Desktop;
using RetroTerm.Desktop.Helpers;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The virtual keyboard's own window snaps under the main window (Ronny, 3 December 2026): top
/// edge on the main window's bottom edge, centred under it, moving and following a resize with
/// it, kept on the screen, unsnapped by a drag away and snapped again by a drop near the spot.
/// </summary>
[Collection("Avalonia")]
public class KeyboardSnapTests
{
    private static readonly PixelRect Screen = new PixelRect(0, 0, 1920, 1040);

    [Fact]
    public void ItSitsCentredUnderTheMainWindow()
    {
        PixelPoint spot = KeyboardSnap.Place(new PixelRect(100, 100, 800, 500), new PixelSize(600, 250), Screen);
        Assert.Equal(new PixelPoint(200, 600), spot);
    }

    [Fact]
    public void NearTheBottomOfTheScreenItGoesUpOverTheMainWindowRatherThanOffTheScreen()
    {
        PixelPoint spot = KeyboardSnap.Place(new PixelRect(100, 700, 800, 300), new PixelSize(600, 250), Screen);
        Assert.Equal(1040 - 250, spot.Y);
    }

    [Fact]
    public void ItStaysInsideTheLeftAndRightEdges()
    {
        Assert.Equal(0, KeyboardSnap.Place(new PixelRect(-300, 100, 400, 300), new PixelSize(600, 250), Screen).X);
        Assert.Equal(1920 - 600, KeyboardSnap.Place(new PixelRect(1700, 100, 400, 300), new PixelSize(600, 250), Screen).X);
    }

    [AvaloniaFact]
    public void TheKeyboardWindowFollowsTheMainWindowAndADragAwayUnsnapsIt()
    {
        var window = new MainWindow { Width = 800, Height = 500, WorkingAreaForTesting = Screen };
        window.Show();
        window.Position = new PixelPoint(100, 100);
        try
        {
            VirtualKeyboardWindow keyboard = window.ToggleVirtualKeyboardForTesting();
            Dispatcher.UIThread.RunJobs();
            Assert.True(keyboard.IsVisible);
            Assert.Equal(Expected(window, keyboard), keyboard.Position);
            Assert.Equal(window.Position.Y + Outer(window).Height, keyboard.Position.Y);

            // The main window moves: the keyboard comes along.
            window.Position = new PixelPoint(300, 50);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(Expected(window, keyboard), keyboard.Position);

            // The main window gets wider: the keyboard stays centred under it.
            window.Width = 1000;
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(Expected(window, keyboard), keyboard.Position);

            // Near the bottom of the screen: kept inside it.
            window.Position = new PixelPoint(300, 900);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(Screen.Bottom, keyboard.Position.Y + Outer(keyboard).Height);

            // Dragged away: unsnapped, and it stays put when the main window moves.
            window.Position = new PixelPoint(100, 100);
            Dispatcher.UIThread.RunJobs();
            keyboard.Position = new PixelPoint(1200, 50);
            Dispatcher.UIThread.RunJobs();
            Assert.False(window.KeyboardSnappedForTesting);
            window.Position = new PixelPoint(150, 120);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(new PixelPoint(1200, 50), keyboard.Position);

            // Dropped near the spot again: snapped, exactly on it.
            PixelPoint spot = Expected(window, keyboard);
            keyboard.Position = new PixelPoint(spot.X + 10, spot.Y - 12);
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.KeyboardSnappedForTesting);
            Assert.Equal(spot, keyboard.Position);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// Hooking back on (Ronny, 4 December 2026: "it can get hooked again"): dropped anywhere along
    /// the main window's bottom edge, its top edge within 60 pixels of it, the keyboard hooks on
    /// and is centred; dropped farther off it stays where it is, and the window's Attach to main
    /// window button, which runs ui.keyboard.attach, hooks it on from anywhere.
    /// </summary>
    [AvaloniaFact]
    public async System.Threading.Tasks.Task ItHooksOnWhenDroppedAlongTheBottomEdgeOrByItsAttachButton()
    {
        var window = new MainWindow { Width = 800, Height = 500, WorkingAreaForTesting = Screen };
        window.Show();
        window.Position = new PixelPoint(100, 100);
        try
        {
            VirtualKeyboardWindow keyboard = window.ToggleVirtualKeyboardForTesting();
            Dispatcher.UIThread.RunJobs();
            Button attach = keyboard.AttachButton;
            Assert.True(attach.IsVisible && TopLevel.GetTopLevel(attach) == keyboard, "the attach button is in the keyboard window's top bar");
            Assert.False(attach.IsEnabled);

            // Dragged away: unhooked, and the button can be used.
            keyboard.Position = new PixelPoint(1200, 50);
            Dispatcher.UIThread.RunJobs();
            Assert.False(window.KeyboardSnappedForTesting);
            Assert.True(attach.IsEnabled);
            using (RenderedScreenshot.CaptureWindow(keyboard, "keyboard-attach-button-dark")) { }
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Light, persist: false);
            Dispatcher.UIThread.RunJobs();
            using (RenderedScreenshot.CaptureWindow(keyboard, "keyboard-attach-button-light")) { }
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            Dispatcher.UIThread.RunJobs();

            // Dropped near the bottom edge but far to the side of the centred spot (the old
            // 24-pixel rule missed this): hooked on, and centred.
            PixelPoint spot = Expected(window, keyboard);
            keyboard.Position = new PixelPoint(window.Position.X + 20, spot.Y + 50);
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.KeyboardSnappedForTesting);
            Assert.Equal(spot, keyboard.Position);
            Assert.False(attach.IsEnabled);

            // Dropped 80 pixels below the edge: stays where it was put.
            keyboard.Position = new PixelPoint(spot.X, spot.Y + 80);
            Dispatcher.UIThread.RunJobs();
            Assert.False(window.KeyboardSnappedForTesting);
            Assert.Equal(new PixelPoint(spot.X, spot.Y + 80), keyboard.Position);

            // The button (ui.keyboard.attach) hooks it on from anywhere.
            keyboard.Position = new PixelPoint(1200, 50);
            Dispatcher.UIThread.RunJobs();
            Assert.True((await window.RunUiCommandAsync("ui.keyboard.attach")).Success);
            Dispatcher.UIThread.RunJobs();
            Assert.True(window.KeyboardSnappedForTesting);
            Assert.Equal(spot, keyboard.Position);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// The keyboard icon button just right of the bottom theme picker (Ronny, 3 December 2026):
    /// RetroFrame's keyboard icon, the tooltip "Virtual keyboard", a click opens and closes the
    /// keyboard, and it is drawn pressed exactly while the keyboard is open, also when it is
    /// docked and when the keyboard window is closed by its own close button.
    /// </summary>
    [AvaloniaFact]
    public void TheKeyboardButtonOpensAndClosesTheKeyboardAndShowsWhetherItIsOpen()
    {
        var window = new MainWindow { Width = 900, Height = 600, WorkingAreaForTesting = Screen };
        window.Show();
        try
        {
            IconToggleButton button = window.KeyboardButtonForTesting!;
            Assert.NotNull(button);
            Assert.Equal(LineIcons.Keyboard, button.Icon);
            Assert.Equal("Virtual keyboard", button.Tip);
            Assert.Same(window.ThemePickerForTesting!.Parent, button.Parent);
            var row = (Panel)button.Parent!;
            Assert.Equal(row.Children.IndexOf(window.ThemePickerForTesting!) + 1, row.Children.IndexOf(button));
            Assert.False(button.IsChecked == true);

            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            VirtualKeyboardWindow keyboard = window.ToggleVirtualKeyboardForTesting();
            // The toggle above closed it again; the button followed both ways.
            Assert.False(keyboard.IsVisible);
            Assert.False(button.IsChecked == true, "the button stays pressed with the keyboard closed");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.True(keyboard.IsVisible, "the button did not open the keyboard");
            Assert.True(button.IsChecked == true, "the button is not pressed with the keyboard open");

            // Docked: still open, still pressed.
            Assert.True(window.DockTool("virtual-keyboard").Success);
            Dispatcher.UIThread.RunJobs();
            Assert.True(button.IsChecked == true, "the button is not pressed with the keyboard docked");
            Assert.True(window.UndockTool("virtual-keyboard").Success);
            Dispatcher.UIThread.RunJobs();

            // Hidden by its own window's close: the button lets go.
            keyboard.Hide();
            Dispatcher.UIThread.RunJobs();
            Assert.False(button.IsChecked == true, "the button stays pressed after the keyboard window closed");

            // Pictures to look at: the pressed button by the theme picker, and the keyboard window
            // with no keyboard for a VT100 tab, in the dark and the light theme.
            window.AddTabForTesting("vax", "VT100");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            string[] names = { "dark", "light" };
            for (int t = 0; t < names.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(t == 0 ? BuiltInThemes.Dark : BuiltInThemes.Light, persist: false);
                Dispatcher.UIThread.RunJobs();
                Assert.True(keyboard.ShowsNoKeyboard);
                using (RenderedScreenshot? shot = RenderedScreenshot.CaptureWindow(window, "keyboard-button-" + names[t], saveZoom: 1))
                    Assert.NotNull(shot);
                using (RenderedScreenshot? shot = RenderedScreenshot.CaptureWindow(keyboard, "keyboard-none-" + names[t], saveZoom: 1))
                    Assert.NotNull(shot);
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            window.Close();
        }
    }

    private static PixelPoint Expected(Window main, Window keyboard) =>
        KeyboardSnap.Place(new PixelRect(main.Position, Outer(main)), Outer(keyboard), Screen);

    private static PixelSize Outer(Window window)
    {
        Size size = window.FrameSize ?? window.ClientSize;
        return new PixelSize((int)System.Math.Round(size.Width * window.RenderScaling), (int)System.Math.Round(size.Height * window.RenderScaling));
    }
}
