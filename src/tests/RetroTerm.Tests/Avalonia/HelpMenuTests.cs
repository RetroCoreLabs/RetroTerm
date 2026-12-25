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
using Avalonia.Interactivity;
using Avalonia.Threading;

using RetroTerm.Desktop;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Help menu: the 3270 introduction opens on the docs site (Ronny, 23 November 2026).
/// </summary>
[Collection("Avalonia")]
public class HelpMenuTests
{
    [AvaloniaFact]
    public async Task TheIntroductionItemOpensTheDocsSitePage()
    {
        var window = new MainWindow();
        Uri? opened = null;
        window.OpenWebPageForTesting = uri =>
        {
            opened = uri;
            return Task.CompletedTask;
        };

        MenuItem? item = window.FindControl<MenuItem>("Ibm3270IntroductionMenuItem");
        Assert.NotNull(item);
        item.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
        await Task.Yield();

        Assert.Equal(new Uri(MainWindow.Ibm3270IntroductionUrl), opened);
        window.Close();
    }

    [AvaloniaFact]
    public void AboutListsEveryTerminalEveryConnectionAndTheDotNetVersions()
    {
        // Ronny, 20 December 2026: the About text should list what .NET it is built against, and
        // all the terminals, protocols and features. Terminals and protocols are read from the
        // lists the dialogs use, so a new one cannot be missing here.
        string about = AboutText.Build();

        string[] types = RetroTerm.Core.Configuration.EmulatorFactory.AvailableEmulators;
        for (int i = 0; i < types.Length; i++)
        {
            Assert.Contains(types[i], about, StringComparison.Ordinal);
        }

        string[] families = RetroTerm.Core.Protocols.ConnectionFactory.Ibm3270DisplayFamilies;
        for (int i = 0; i < families.Length; i++)
        {
            Assert.Contains(families[i], about, StringComparison.Ordinal);
        }

        Assert.Contains("IBM-3287-1 printer", about, StringComparison.Ordinal);
        Assert.Contains("IBM-1403 line printer", about, StringComparison.Ordinal);
        Assert.Contains("Connections: Telnet, SSH, TN3270 and TN3270E, serial line, ND-100 gateway, OPCOM simulator, Hercules line printer socket", about, StringComparison.Ordinal);

        // .NET: what it was built for, the SDK that built it (stamped by Directory.Build.props),
        // and what it runs on.
        Assert.Contains("Built for .NET 11", about, StringComparison.Ordinal);
        Assert.DoesNotContain("SDK unknown", about, StringComparison.Ordinal);
        Assert.Contains("with the .NET SDK " + RetroTerm.Core.BuildIdentity.DotNetSdk, about, StringComparison.Ordinal);
        Assert.Contains("Running on .NET", about, StringComparison.Ordinal);
        Assert.Contains("User interface: Avalonia 12", about, StringComparison.Ordinal);

        // The stale claims are gone: there is no ANSI terminal type.
        Assert.DoesNotContain("ANSI", about, StringComparison.Ordinal);
    }

    [AvaloniaFact]
    public async Task AboutOpensSettingsAtTheAboutSection()
    {
        // Help, About is the About section of Settings, never a window of its own (UI style guide
        // section 4, Ronny 2 December 2026); it says what the About window said.
        var (window, _) = SettingsTabHost.Open();
        try
        {
            await window.RunUiCommandAsync("ui.settings.cancel");
            Dispatcher.UIThread.RunJobs();
            Assert.Null(window.SettingsViewForTesting);

            window.FindControl<MenuItem>("AboutMenuItem")!.RaiseEvent(new RoutedEventArgs(MenuItem.ClickEvent));
            await Task.Yield();
            Dispatcher.UIThread.RunJobs();
            var view = window.SettingsViewForTesting;
            Assert.NotNull(view);
            Assert.Equal("About", view.SettingsPage.SelectedSection);
            // The text is AboutText's (made from the program since 20 December 2026).
            Assert.Equal(AboutText.Build(), view.SettingsPage.About);
            // No About window opened beside the tab.
            Assert.Empty(window.OwnedWindows);

            // The command takes a section in any case, and names the sections for one it lacks.
            Assert.True((await window.RunUiCommandAsync("ui.settings.open", "section", "kermit")).Success);
            Assert.Equal("Kermit", view.SettingsPage.SelectedSection);
            var none = await window.RunUiCommandAsync("ui.settings.open", "section", "Nowhere");
            Assert.False(none.Success);
            Assert.Contains("Appearance, Kermit", none.Error, StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    }
    [AvaloniaFact]
    public void TheAddressIsTheIntroductionDocumentAsDocfxPublishesIt()
    {
        // DocFX writes docs\X.md to docs/X.html under the site root; the document must exist
        // and be in the site's file list, or the link goes nowhere.
        string root = RepoRoot();
        Assert.True(File.Exists(Path.Combine(root, "docs", "IBM3270-INTRODUCTION.md")));
        string docfx = File.ReadAllText(Path.Combine(root, "src", "docfx", "docfx.json"));
        Assert.Contains("\"docs/IBM3270-INTRODUCTION.md\"", docfx, StringComparison.Ordinal);
        Assert.EndsWith("/RetroTerm/docs/IBM3270-INTRODUCTION.html", MainWindow.Ibm3270IntroductionUrl, StringComparison.Ordinal);
    }

    private static string RepoRoot()
    {
        string? dir = AppContext.BaseDirectory;
        while (dir != null && !File.Exists(Path.Combine(dir, "src", "RetroTerm.slnx")))
        {
            dir = Path.GetDirectoryName(dir);
        }

        Assert.NotNull(dir);
        return dir;
    }
}
