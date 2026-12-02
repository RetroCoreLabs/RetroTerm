//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;

using RetroFrame.Avalonia.Controls;

using RetroTerm.Core.Configuration;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// One colour per connection type everywhere (Ronny, 2 December 2026): in Manage Connections
/// each saved connection has its type's tinted tile beside its protocol badge, and the badge is
/// in the same kind colour (the theme's shade of it), so Serial is slate, not orange.
/// </summary>
[Collection("Avalonia")]
public sealed class ConnectionKindColourTests
{
    [AvaloniaFact]
    public async Task EachTypeHasItsTileAndItsBadgeInTheKindColour()
    {
        string path = Path.Combine(Path.GetTempPath(), "RetroTermKinds-" + System.Guid.NewGuid().ToString("N") + ".json");
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "connection-kinds-dark", "connection-kinds-light" };
        try
        {
            var configs = new ConfigurationManager(path);
            string[] protocols = { "Telnet", "SSH", "Serial", "Gateway", "TN3270", "OpcomSimulator" };
            for (int i = 0; i < protocols.Length; i++)
            {
                await configs.AddAsync(new HostConfiguration { Name = protocols[i] + " machine", Host = "host" + i, Port = 23, Protocol = protocols[i] });
            }

            for (int t = 0; t < themes.Length; t++)
            {
                ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                var window = new ManageConnectionsWindow(configs) { Width = 900, Height = 500 };
                window.Show();
                try
                {
                    Dispatcher.UIThread.RunJobs();
                    List<ItemTile> tiles = new List<ItemTile>();
                    Border? serialBadge = null;
                    Border? opcomBadge = null;
                    IEnumerable<Visual> all = window.GetVisualDescendants();
                    using (IEnumerator<Visual> walk = all.GetEnumerator())
                    {
                        while (walk.MoveNext())
                        {
                            if (walk.Current is ItemTile tile) tiles.Add(tile);
                            if (walk.Current is Border b && b.Name == "ProtocolBadge" && b.Child is TextBlock text)
                            {
                                if (text.Text == "SER") serialBadge = b;
                                if (text.Text == "SIM") opcomBadge = b;
                            }
                        }
                    }

                    // Five types have a kind and a tile; the OPCOM simulator has neither.
                    Assert.Equal(5, tiles.Count);
                    Assert.NotNull(serialBadge);
                    Assert.Equal(Colour(window, "UiItemSlateBrush"), Assert.IsAssignableFrom<ISolidColorBrush>(serialBadge!.BorderBrush).Color);
                    Assert.NotEqual(Color.Parse("#FF8C00"), Assert.IsAssignableFrom<ISolidColorBrush>(serialBadge.BorderBrush).Color);
                    Assert.NotNull(opcomBadge);

                    using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window, names[t], saveZoom: 1)!;
                    Assert.NotNull(shot);
                }
                finally
                {
                    window.Close();
                }
            }
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(BuiltInThemes.Dark, persist: false);
            if (File.Exists(path)) File.Delete(path);
        }
    }

    private static Color Colour(Window window, string key)
    {
        Assert.True(window.TryFindResource(key, window.ActualThemeVariant, out object? value), key + " not found");
        return Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;
    }
}
