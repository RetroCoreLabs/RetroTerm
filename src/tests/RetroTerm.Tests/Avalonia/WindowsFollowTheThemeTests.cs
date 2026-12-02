//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

using Avalonia.Collections;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using Avalonia.Media;
using Avalonia.Threading;

using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Windows that used fixed hex colours (UI style guide section 9 and its RetroTerm list): every
/// colour must come from the theme. Each window is opened in the Dark and the Light theme; the
/// window background must be the theme's window colour, and no text may keep the same colour in
/// both themes, which is what a fixed colour does. A PNG of each is written for a person to look at.
/// </summary>
[Collection("Avalonia")]
public sealed class WindowsFollowTheThemeTests : System.IDisposable
{
    public void Dispose()
    {
        ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
    }

    /// <summary>
    /// The keyboard reference window, including the rows it builds in code.
    /// </summary>
    [AvaloniaFact]
    public void TheKeyboardReferenceWindowFollowsTheTheme()
    {
        CheckWindow(() => new KeyboardReferenceWindow("TDV2200"), "keyboard-reference");
    }

    /// <summary>
    /// The window a terminal tab pops out into.
    /// </summary>
    [AvaloniaFact]
    public void ThePopOutWindowFollowsTheTheme()
    {
        CheckWindow(() => new TerminalPopoutWindow(), "terminal-popout");
    }

    /// <summary>
    /// The connections window, whose controls are built in code and used fixed brushes kept in
    /// static fields.
    /// </summary>
    [AvaloniaFact]
    public void TheConnectionsWindowFollowsTheTheme()
    {
        // A configuration file of its own in %TEMP%, never the user's real one.
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermThemeFollow-" + System.Guid.NewGuid().ToString("N") + ".json");
        try
        {
            CheckWindow(() => new ManageConnectionsWindow(new RetroTerm.Core.Configuration.ConfigurationManager(path)), "manage-connections");
        }
        finally
        {
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
            }
        }
    }

    /// <summary>
    /// The gateway disc window, whose rows are built in code.
    /// </summary>
    [AvaloniaFact]
    public void TheGatewayDiscWindowFollowsTheTheme()
    {
        using var listener = new RetroTerm.Core.Protocols.WebSocket.Gateway.GatewayListener();
        CheckWindow(() => new GatewayDiskConfigWindow(listener, new RetroTerm.Core.Protocols.WebSocket.Gateway.GatewayDiskSettings()), "gateway-disk-config");
    }

    /// <summary>
    /// <see cref="ThemeBrushes.Bind"/> called a second time on the same property replaces the
    /// first binding (a status label goes from "connected" to "not connected"), and the colour
    /// then follows a theme change.
    /// </summary>
    [AvaloniaFact]
    public void ABoundColourCanBeChangedAndFollowsTheTheme()
    {
        ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
        var label = new TextBlock { Text = "state" };
        var window = new Window { Content = label };
        window.Show();
        try
        {
            ThemeBrushes.Bind(label, TextBlock.ForegroundProperty, "SuccessBrush");
            ThemeBrushes.Bind(label, TextBlock.ForegroundProperty, "ErrorBrush");
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(ThemeColour(window, "ErrorBrush"), Assert.IsAssignableFrom<ISolidColorBrush>(label.Foreground).Color);

            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Light, persist: false);
            Dispatcher.UIThread.RunJobs();
            Assert.Equal(ThemeColour(window, "ErrorBrush"), Assert.IsAssignableFrom<ISolidColorBrush>(label.Foreground).Color);
            // The theme as shown: its window colours are RetroFrame's (BuiltInThemes.WithFrameColours).
            Assert.Equal(ThemeManager.Instance.CurrentTheme.Error, Assert.IsAssignableFrom<ISolidColorBrush>(label.Foreground).Color);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>
    /// The connections window open while the theme changes from Dark to Light ends with the same
    /// colours as one opened in Light, including the controls it builds in code.
    /// </summary>
    [AvaloniaFact]
    public void TheConnectionsWindowRecoloursWhileOpen()
    {
        string path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "RetroTermThemeFollow-" + System.Guid.NewGuid().ToString("N") + ".json");
        try
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            var open = new ManageConnectionsWindow(new RetroTerm.Core.Configuration.ConfigurationManager(path));
            open.Show();
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Light, persist: false);
            Dispatcher.UIThread.RunJobs();
            var fresh = new ManageConnectionsWindow(new RetroTerm.Core.Configuration.ConfigurationManager(path));
            fresh.Show();
            Dispatcher.UIThread.RunJobs();
            try
            {
                var a = new List<TextBlock>();
                var b = new List<TextBlock>();
                CollectTextBlocks(open, a);
                CollectTextBlocks(fresh, b);
                Assert.Equal(b.Count, a.Count);
                for (int i = 0; i < a.Count; i++)
                {
                    Color was = Assert.IsAssignableFrom<ISolidColorBrush>(a[i].Foreground).Color;
                    Color should = Assert.IsAssignableFrom<ISolidColorBrush>(b[i].Foreground).Color;
                    Assert.True(was == should, "text \"" + a[i].Text + "\" kept " + was + " after the change; a fresh window has " + should);
                }
            }
            finally
            {
                open.Close();
                fresh.Close();
            }
        }
        finally
        {
            if (System.IO.File.Exists(path))
            {
                System.IO.File.Delete(path);
            }
        }
    }

    private static void CheckWindow(System.Func<Window> make, string name)
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        var firstColours = new List<Color>();
        for (int t = 0; t < themes.Length; t++)
        {
            ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
            Window window = make();
            try
            {
                window.Show();
                Dispatcher.UIThread.RunJobs();
                using (RenderedScreenshot.CaptureWindow(window, name + "-" + (t == 0 ? "dark" : "light"), saveZoom: 1))
                {
                }

                Color background = Assert.IsAssignableFrom<ISolidColorBrush>(window.Background).Color;
                Assert.Equal(ThemeColour(window, "WindowBackgroundBrush"), background);

                var texts = new List<TextBlock>();
                CollectTextBlocks(window, texts);
                Assert.True(texts.Count > 0, "the window has no text");
                for (int i = 0; i < texts.Count; i++)
                {
                    Color c = Assert.IsAssignableFrom<ISolidColorBrush>(texts[i].Foreground).Color;
                    if (t == 0)
                    {
                        firstColours.Add(c);
                    }
                    else
                    {
                        Assert.True(firstColours[i] != c,
                            "text \"" + texts[i].Text + "\" in " + name + " is " + c + " in both themes - a fixed colour");
                    }
                }
            }
            finally
            {
                window.Close();
            }
        }
    }

    private static Color ThemeColour(Window window, string key)
    {
        Assert.True(window.TryFindResource(key, window.ActualThemeVariant, out object? value), key + " is not a resource");
        return Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
    }

    private static void CollectTextBlocks(ILogical node, List<TextBlock> found)
    {
        // A button draws its caption in the button style's colour, which the button-style step
        // checks; this test is about colours the window itself sets.
        if (node is Button)
        {
            return;
        }

        if (node is TextBlock tb && tb.Foreground != null)
        {
            found.Add(tb);
        }

        IAvaloniaReadOnlyList<ILogical> children = node.LogicalChildren;
        for (int i = 0; i < children.Count; i++)
        {
            CollectTextBlocks(children[i], found);
        }
    }
}
