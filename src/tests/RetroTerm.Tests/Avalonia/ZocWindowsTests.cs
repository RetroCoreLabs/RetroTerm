//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Desktop.Controls;
using RetroTerm.Desktop.Models;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using RetroTerm.Tests.TDV;
using SkiaSharp;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// The two windows of PLAN.md item 23 (from ZOC): Automatic Replies and All Tabs. Each is rendered
/// in the dark and the light theme, the PNGs are written for a person to look at, and the colours
/// that matter are checked against the theme.
/// </summary>
[Collection("Avalonia")]
public sealed class ZocWindowsTests : IDisposable
{
    public void Dispose()
    {
        ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
    }

    private static List<AutoReplyRule> SampleRules() => new List<AutoReplyRule>
    {
        new AutoReplyRule { Pattern = "login:", Reply = "guest\\r", OncePerConnection = true },
        new AutoReplyRule { Pattern = "--More--", Reply = " ", Anywhere = true },
        new AutoReplyRule { Pattern = "Password:", Reply = "secret\\r", IgnoreCase = true, Enabled = false },
    };

    [AvaloniaFact]
    public void TheAutoReplyWindowIsDrawnInTheThemesColours()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "auto-replies-dark", "auto-replies-light" };
        for (int t = 0; t < themes.Length; t++)
        {
            ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
            var window = new AutoReplyWindow("unix", SampleRules(), new[] { "login-unix" }, true, _ => Task.FromResult("saved"));
            window.Show();
            Dispatcher.UIThread.RunJobs();
            try
            {
                using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, names[t], saveZoom: 1)!;
                DataGrid grid = window.Editor.FindControl<DataGrid>("RuleGrid")!;
                Assert.Equal(5, grid.Columns.Count);
                for (int i = 0; i < grid.Columns.Count; i++) Assert.True(grid.Columns[i].CanUserSort);

                List<Border> badges = FindAll<Border>(grid, b => b.Classes.Contains("badge"));
                Assert.Equal(3, badges.Count);
                Border prompt = badges.Find(b => b.Classes.Contains("prompt"))!;
                Border anywhere = badges.Find(b => b.Classes.Contains("anywhere"))!;
                Assert.Equal(Theme(window, "AccentBrush"), PixelIn(window, shot, prompt, 3, prompt.Bounds.Height / 2));
                Assert.Equal(Theme(window, "SuccessBrush"), PixelIn(window, shot, anywhere, 3, anywhere.Bounds.Height / 2));

                // Row 0 is chosen and the editor shows it; the first row cannot move up.
                Assert.Equal("login:", window.Editor.FindControl<TextBox>("PatternBox")!.Text);
                Assert.False(window.Editor.FindControl<Button>("UpButton")!.IsEnabled);
                Assert.True(window.Editor.FindControl<Button>("DownButton")!.IsEnabled);
                Assert.False(window.Editor.FindControl<StackPanel>("EmptyState")!.IsVisible);
            }
            finally
            {
                window.Close();
            }
        }
    }

    [AvaloniaFact]
    public async Task EditingAndSavingHandsTheRulesOver()
    {
        List<AutoReplyRule>? saved = null;
        var window = new AutoReplyWindow("unix", Array.Empty<AutoReplyRule>(), Array.Empty<string>(), false,
            rules => { saved = rules; return Task.FromResult("in use"); });
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try
        {
            // Empty: the empty-state text, and nothing to delete.
            Assert.True(window.Editor.FindControl<StackPanel>("EmptyState")!.IsVisible);
            Assert.False(window.Editor.FindControl<Button>("DeleteButton")!.IsEnabled);

            window.AddRule();
            await window.SaveAsync();
            Assert.Null(saved);
            Assert.Contains("no text to look for", window.StatusTextForTesting);

            window.Editor.FindControl<TextBox>("PatternBox")!.Text = "login:";
            window.Editor.FindControl<TextBox>("ReplyBox")!.Text = "me\\r";
            window.Editor.FindControl<CheckBox>("AnywhereBox")!.IsChecked = true;
            await window.SaveAsync();

            Assert.NotNull(saved);
            Assert.Single(saved!);
            Assert.Equal("login:", saved[0].Pattern);
            Assert.Equal("me\\r", saved[0].Reply);
            Assert.True(saved[0].Anywhere);
            Assert.Equal("in use", window.StatusTextForTesting);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public async Task TheAllTabsWindowShowsLivePicturesAndTypesIntoEveryTab()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "all-tabs-dark", "all-tabs-light" };
        for (int t = 0; t < themes.Length; t++)
        {
            ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
            var connections = new[] { new InMemoryConnection(), new InMemoryConnection() };
            var tabs = new List<TabSession>();
            string[] screens = { "SINTRAN III - VSX/500 K\r\nENTER SYSTEM\r\n@", "Welcome to unix\r\n$ ls\r\nbin  etc  usr\r\n$ " };
            for (int i = 0; i < 2; i++)
            {
                var session = new TerminalSession(new VT100Emulator(80, 24), i == 0 ? "nd-100" : "unix");
                await session.ConnectAsync(connections[i]);
                connections[i].SimulateReceive(Encoding.ASCII.GetBytes(screens[i]));
                await session.FlushAsync();
                tabs.Add(new TabSession(session, new TerminalControl()));
            }

            // A third tab that is not connected: its card says Offline and it is not typed into.
            tabs.Add(new TabSession(new TerminalSession(new VT100Emulator(80, 24), "offline"), new TerminalControl()));

            TabSession? chosen = null;
            var window = new AllTabsWindow(tabs, tabs[0], tab => chosen = tab);
            window.Show();
            Dispatcher.UIThread.RunJobs();
            try
            {
                Dispatcher.UIThread.RunJobs();
                using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, names[t], saveZoom: 1)!;

                Assert.Equal(3, window.Cards.Count);
                Assert.Equal(Theme(window, "SuccessBrush"), PixelIn(window, shot, window.Cards[0].Badge, 3, window.Cards[0].Badge.Bounds.Height / 2));
                Assert.Equal(Theme(window, "SectionBackgroundBrush"), PixelIn(window, shot, window.Cards[0].View, window.Cards[0].View.Bounds.Width / 2, window.Cards[0].View.Bounds.Height - 4));

                // The picture really is the screen: text pixels differ from the screen background.
                TabThumbnail picture = window.Cards[1].Picture;
                SKColor background = PixelIn(window, shot, picture, picture.Bounds.Width - 2, picture.Bounds.Height - 2);
                Assert.True(CountOtherThan(window, shot, picture, background) > 20, "the unix picture shows no text");

                window.SetInputForTesting("WHO");
                await window.SendAsync();
                Assert.Equal("WHO\r", connections[0].GetLastSentAsString());
                Assert.Equal("WHO\r", connections[1].GetLastSentAsString());
                Assert.Equal("typed", window.Cards[0].OutcomeText);
                Assert.Equal("not connected", window.Cards[2].OutcomeText);
                Assert.Contains("Typed into 2 of 3", window.StatusTextForTesting);
            }
            finally
            {
                window.Close();
                for (int i = 0; i < tabs.Count; i++) tabs[i].Dispose();
            }

            Assert.Null(chosen);
        }
    }

    /// <summary>
    /// The pictures redraw only when their tab got new screen data, not on a timer (Ronny,
    /// 1 December 2026): an idle tab asks for no redraw however long the window is open, and data
    /// arriving asks for one.
    /// </summary>
    [AvaloniaFact]
    public async Task APictureRedrawsWhenItsTabGetsDataAndNotWhileItIsIdle()
    {
        var connection = new InMemoryConnection();
        var session = new TerminalSession(new VT100Emulator(80, 24), "unix");
        await session.ConnectAsync(connection);
        connection.SimulateReceive(Encoding.ASCII.GetBytes("$ "));
        await session.FlushAsync();
        var tab = new TabSession(session, new TerminalControl());
        var window = new AllTabsWindow(new List<TabSession> { tab }, tab, _ => { });
        window.Show();
        Dispatcher.UIThread.RunJobs();
        try
        {
            TabThumbnail picture = window.Cards[0].Picture;
            int before = picture.RedrawRequestsForTesting;

            // Idle for well over the old half-second timer: nothing asks for a redraw.
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (clock.ElapsedMilliseconds < 1200)
            {
                Dispatcher.UIThread.RunJobs();
                await Task.Delay(50);
            }

            Assert.Equal(before, picture.RedrawRequestsForTesting);

            connection.SimulateReceive(Encoding.ASCII.GetBytes("ls\r\nbin etc\r\n$ "));
            await session.FlushAsync();
            Dispatcher.UIThread.RunJobs();
            Assert.True(picture.RedrawRequestsForTesting > before, "new screen data did not ask the picture to redraw");
        }
        finally
        {
            window.Close();
            tab.Dispose();
        }
    }

    /// <summary>
    /// Manage Connections has an Automatic Replies tab with the SAME rule grid and editor as the
    /// window (Ronny, 1 December 2026): the stored rules are shown, an edit marks the form changed,
    /// Save stores it, and a bad rule is refused by number. Drawn in both themes.
    /// </summary>
    [AvaloniaFact]
    public async Task ManageConnectionsEditsAStoredConnectionsRulesBeforeConnecting()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "manage-connections-auto-replies-dark", "manage-connections-auto-replies-light" };
        for (int t = 0; t < themes.Length; t++)
        {
            ThemeManager.Instance.ApplyTheme(themes[t], persist: false);

            // A configuration file of its own in %TEMP%, never the user's real one.
            string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermAutoReplies-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var manager = new RetroTerm.Core.Configuration.ConfigurationManager(path);
                var config = new RetroTerm.Core.Configuration.HostConfiguration { Name = "unix", Protocol = "Telnet", Host = "localhost", Port = 23 };
                config.AutoReplies.AddRange(SampleRules());
                await manager.AddAsync(config);

                var window = new ManageConnectionsWindow(manager);
                window.Width = 1100;
                window.Show();
                window.LoadProfileForTesting(config);
                window.ProfileForTesting.MarkClean();
                window.ShowAutoRepliesTabForTesting();
                Dispatcher.UIThread.RunJobs();
                try
                {
                    AutoReplyEditor editor = window.AutoReplyEditorForTesting!;
                    Assert.Equal(3, editor.CurrentRules().Count);
                    DataGrid grid = editor.FindControl<DataGrid>("RuleGrid")!;
                    Assert.True(grid.IsVisible);

                    using (RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, names[t], saveZoom: 1)!)
                    {
                        List<Border> badges = FindAll<Border>(grid, b => b.Classes.Contains("badge"));
                        Assert.Equal(3, badges.Count);
                        Border prompt = badges.Find(b => b.Classes.Contains("prompt"))!;
                        Assert.Equal(Theme(window, "AccentBrush"), PixelIn(window, shot, prompt, 3, prompt.Bounds.Height / 2));
                    }

                    // An edit marks the form changed and Save stores it with the connection.
                    Assert.False(window.ProfileForTesting.IsDirty);
                    editor.FindControl<TextBox>("ReplyBox")!.Text = "root\\r";
                    Assert.True(window.ProfileForTesting.IsDirty);
                    await window.SaveForTesting();
                    var reread = new RetroTerm.Core.Configuration.ConfigurationManager(path);
                    await reread.LoadAsync();
                    Assert.Equal("root\\r", reread.Configurations[0].AutoReplies[0].Reply);

                    // A rule with no text is refused by number, and nothing is saved.
                    editor.AddRule();
                    await window.SaveForTesting();
                    Assert.True(window.ProfileForTesting.IsDirty);
                    Assert.Equal(4, editor.CurrentRules().Count);
                }
                finally
                {
                    window.Close();
                }
            }
            finally
            {
                if (System.IO.File.Exists(path)) System.IO.File.Delete(path);
            }
        }
    }

    private static int CountOtherThan(Window window, RenderedScreenshot shot, Visual visual, SKColor colour)
    {
        int count = 0;
        for (double y = 1; y < visual.Bounds.Height - 1; y += 2)
        {
            for (double x = 1; x < visual.Bounds.Width - 1; x += 2)
            {
                if (PixelIn(window, shot, visual, x, y) != colour) count++;
            }
        }

        return count;
    }

    private static List<T> FindAll<T>(Visual root, Predicate<T> match)
        where T : Visual
    {
        var found = new List<T>();
        var pending = new List<Visual> { root };
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i] is T item && item.IsVisible && match(item)) found.Add(item);
            pending.AddRange(pending[i].GetVisualChildren());
        }

        return found;
    }

    private static SKColor PixelIn(Window window, RenderedScreenshot shot, Visual visual, double x, double y)
    {
        Point? at = visual.TranslatePoint(new Point(x, y), window);
        Assert.NotNull(at);
        return shot.PixelAt((int)at.Value.X, (int)at.Value.Y);
    }

    private static SKColor Theme(Window window, string key)
    {
        Assert.True(window.TryFindResource(key, window.ActualThemeVariant, out object? value), key + " is not a resource");
        Color c = Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
        return new SKColor(c.R, c.G, c.B, c.A);
    }
}
