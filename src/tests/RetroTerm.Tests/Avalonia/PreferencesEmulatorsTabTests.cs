//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;

using RetroTerm.Core.Protocols.WebSocket.Gateway;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Preferences, Emulators tab (was "Gateway"; redone 1 December 2026 so a normal user can read
/// it): the intro, the five plain network choices with a hover tip each, the picture that
/// changes with the choice, and the Advanced part closed by default. The saved values
/// (eth-enabled, eth-mapping, eth-target) and the spec built from them must be exactly what the
/// old combo box saved, so a settings file written before the change loads unchanged.
/// Uses a preferences file of its own in %TEMP%, never the real one.
/// </summary>
[Collection("Avalonia")]
public sealed class PreferencesEmulatorsTabTests : IDisposable
{
    private static readonly string[] Radios =
    {
        "NetNoneRadio", "NetLanRadio", "NetJoinRadio", "NetStartRadio", "NetSharedRadio"
    };

    private static readonly string[] Labels =
    {
        "No network (cable unplugged)",
        "Your real network - the machine appears on your LAN like another PC",
        "Join a private network another emulator started",
        "Start a private network other emulators can join",
        "Private network shared with emulators on this LAN (no setup needed)"
    };

    private readonly string _prefsFile = Path.Combine(Path.GetTempPath(), "retroterm-emulatorstab-" + Guid.NewGuid().ToString("N") + ".txt");
    private readonly bool _enabled;
    private readonly EthernetMappingMode _mapping;
    private readonly string _target;

    public PreferencesEmulatorsTabTests()
    {
        ThemeManager.PreferencesPathForTesting = _prefsFile;
        var tm = ThemeManager.Instance;
        _enabled = tm.EthernetEnabled;
        _mapping = tm.EthernetMapping;
        _target = tm.EthernetTarget;
        tm.EthernetEnabled = false;
        tm.EthernetMapping = EthernetMappingMode.None;
        tm.EthernetTarget = string.Empty;
    }

    public void Dispose()
    {
        var tm = ThemeManager.Instance;
        tm.EthernetEnabled = _enabled;
        tm.EthernetMapping = _mapping;
        tm.EthernetTarget = _target;
        tm.ApplyTheme(BuiltInThemes.Dark, persist: false);
        ThemeManager.PreferencesPathForTesting = RetroTerm.Tests.Avalonia.TestApp.PreferencesFile;
        if (File.Exists(_prefsFile)) File.Delete(_prefsFile);
    }

    [AvaloniaFact]
    public void TheTabHasThePlainWordsATipOnEveryControlAndAdvancedClosed()
    {
        var window = Open();
        try
        {
            Assert.NotNull(FindTab(window, "Emulators"));
            Assert.Null(FindTab(window, "Gateway"));

            string intro = window.FindControl<TextBlock>("EmulatorsIntroText")!.Text!;
            Assert.StartsWith("Only needed if you run a RetroCore emulator, such as the ND-100 emulator nd100x.", intro, StringComparison.Ordinal);
            Assert.Contains("can ignore this tab", intro, StringComparison.Ordinal);
            Assert.Equal("Let emulators connect", window.FindControl<CheckBox>("GatewayEnabledCheck")!.Content);

            for (int i = 0; i < Radios.Length; i++)
            {
                RadioButton radio = window.FindControl<RadioButton>(Radios[i])!;
                Assert.Equal(Labels[i], radio.Content);
                Assert.False(string.IsNullOrWhiteSpace(ToolTip.GetTip(radio) as string), Radios[i] + " has no tip");
            }

            Assert.Contains("Npcap", (string)ToolTip.GetTip(window.FindControl<RadioButton>("NetLanRadio")!)!, StringComparison.Ordinal);
            Assert.Contains("private network", (string)ToolTip.GetTip(window.FindControl<RadioButton>("NetLanRadio")!)!, StringComparison.Ordinal);

            string[] others =
            {
                "GatewayEnabledCheck", "GatewayPortUpDown", "EthernetAdapterCombo", "EmulatorsAdvancedButton",
                "EthernetCaptureCheck", "EthernetCaptureFileBox"
            };
            for (int i = 0; i < others.Length; i++)
            {
                Control control = window.FindControl<Control>(others[i])!;
                Assert.False(string.IsNullOrWhiteSpace(ToolTip.GetTip(control) as string), others[i] + " has no tip");
            }

            // Advanced is closed until asked for, and the button opens and closes it.
            StackPanel advanced = window.FindControl<StackPanel>("EmulatorsAdvancedPanel")!;
            Button button = window.FindControl<Button>("EmulatorsAdvancedButton")!;
            Assert.False(advanced.IsVisible);
            Assert.Equal("Show advanced (troubleshooting)", button.Content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.True(advanced.IsVisible);
            Assert.Equal("Hide advanced (troubleshooting)", button.Content);
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.False(advanced.IsVisible);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Every choice saves the same mapping, value and spec the old combo box did.</summary>
    [AvaloniaFact]
    public void EveryChoiceSavesTheSameSettingsAsBefore()
    {
        var window = Open();
        try
        {
            var tm = ThemeManager.Instance;
            TextBox box = window.FindControl<TextBox>("EthernetTargetBox")!;

            Pick(window, "NetJoinRadio");
            Type(box, "10.0.0.5:3094");
            AssertSaved(window, true, EthernetMappingMode.JoinSegment, "10.0.0.5:3094", "tcp:10.0.0.5:3094");

            Pick(window, "NetStartRadio");
            Type(box, "4000");
            AssertSaved(window, true, EthernetMappingMode.HostSegment, "4000", "listen:4000");

            Pick(window, "NetSharedRadio");
            Type(box, "239.1.2.3:5000");
            AssertSaved(window, true, EthernetMappingMode.Multicast, "239.1.2.3:5000", "udp:239.1.2.3:5000");

            // No network: switched off, the last choice and its value kept, as the old unticked
            // "Carry the machine's Ethernet frames" box did.
            Pick(window, "NetNoneRadio");
            AssertSaved(window, false, EthernetMappingMode.Multicast, "239.1.2.3:5000", "none");

            // Your real network: the pcap mapping, with the adapter's system name (none here
            // when the test machine has no capture driver).
            Pick(window, "NetLanRadio");
            window.Save();
            Assert.True(tm.EthernetEnabled);
            Assert.Equal(EthernetMappingMode.HostAdapter, tm.EthernetMapping);
            Assert.Equal(EthernetMappingSpec.Build(true, EthernetMappingMode.HostAdapter, tm.EthernetTarget), tm.BuildEthernetSpec());
            Assert.Contains("eth-mapping=" + (int)EthernetMappingMode.HostAdapter, File.ReadAllText(_prefsFile), StringComparison.Ordinal);
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>A settings file written before the change opens on the matching choice and is
    /// not rewritten by opening the window.</summary>
    [AvaloniaFact]
    public void AnOldSettingsFileLoadsUnchanged()
    {
        string[] files =
        {
            "eth-enabled=True\neth-mapping=2\neth-target=192.168.1.9:3094\neth-segment=0\n",
            "eth-enabled=False\neth-mapping=3\neth-target=4000\neth-segment=0\n"
        };
        string[] expectRadio = { "NetJoinRadio", "NetNoneRadio" };
        EthernetMappingMode[] expectMode = { EthernetMappingMode.JoinSegment, EthernetMappingMode.HostSegment };

        for (int f = 0; f < files.Length; f++)
        {
            File.WriteAllText(_prefsFile, files[f]);
            ThemeManager.Instance.LoadPreferencesForTesting();
            DateTime written = File.GetLastWriteTimeUtc(_prefsFile);

            var window = Open();
            try
            {
                Assert.True(window.FindControl<RadioButton>(expectRadio[f])!.IsChecked);
                Assert.Equal(expectMode[f], ThemeManager.Instance.EthernetMapping);
                Assert.Equal(files[f], File.ReadAllText(_prefsFile));
                Assert.Equal(written, File.GetLastWriteTimeUtc(_prefsFile));
                if (f == 0)
                {
                    Assert.Equal("192.168.1.9:3094", window.FindControl<TextBox>("EthernetTargetBox")!.Text);
                    Assert.Equal("tcp:192.168.1.9:3094", ThemeManager.Instance.BuildEthernetSpec());
                }
                else
                {
                    Assert.Equal("none", ThemeManager.Instance.BuildEthernetSpec());

                    // The kept choice comes back with its value when it is picked again.
                    Pick(window, "NetStartRadio");
                    Assert.Equal("4000", window.FindControl<TextBox>("EthernetTargetBox")!.Text);
                    Assert.Equal("none", ThemeManager.Instance.BuildEthernetSpec());
                    window.Save();
                    Assert.Equal("listen:4000", ThemeManager.Instance.BuildEthernetSpec());
                }
            }
            finally
            {
                window.Close();
            }
        }
    }

    /// <summary>
    /// "Join" has a one-click target for RetroServer's COSMOS hub on this PC: the button fills
    /// the address from the one constant, saves it like typing would, carries a tip saying what
    /// it is, and is shown for "Join" only. "Start a private network" says it takes many
    /// machines and that RetroIO's listen: takes one.
    /// </summary>
    [AvaloniaFact]
    public void TheCosmosHubButtonFillsTheJoinAddress()
    {
        var window = Open();
        try
        {
            Button hub = window.FindControl<Button>("EthernetCosmosHubButton")!;
            TextBox box = window.FindControl<TextBox>("EthernetTargetBox")!;
            Assert.Equal("RetroServer's COSMOS hub on this PC", hub.Content);
            string tip = (string)ToolTip.GetTip(hub)!;
            Assert.Contains("127.0.0.1:5010", tip, StringComparison.Ordinal);
            Assert.Contains("RetroServer", tip, StringComparison.Ordinal);

            Pick(window, "NetStartRadio");
            Assert.False(hub.IsVisible);
            string startTip = (string)ToolTip.GetTip(window.FindControl<RadioButton>("NetStartRadio")!)!;
            Assert.Contains("many machines", startTip, StringComparison.Ordinal);
            Assert.Contains("In RetroIO, listen:PORT takes only one machine", startTip, StringComparison.Ordinal);
            Assert.Contains("Any number of machines", window.FindControl<TextBlock>("EthernetHintText")!.Text!, StringComparison.Ordinal);

            Pick(window, "NetJoinRadio");
            Assert.True(hub.IsVisible);
            Assert.Equal("127.0.0.1:3094", box.Text);

            hub.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Dispatcher.UIThread.RunJobs();
            Assert.Equal("127.0.0.1:5010", box.Text);
            AssertSaved(window, true, EthernetMappingMode.JoinSegment, "127.0.0.1:5010", "tcp:127.0.0.1:5010");

            // Round trip through the temporary preferences file.
            ThemeManager.Instance.EthernetTarget = string.Empty;
            ThemeManager.Instance.LoadPreferencesForTesting();
            Assert.Equal("127.0.0.1:5010", ThemeManager.Instance.EthernetTarget);
            Assert.Equal("tcp:127.0.0.1:5010", ThemeManager.Instance.BuildEthernetSpec());
        }
        finally
        {
            window.Close();
        }

        var reopened = Open();
        try
        {
            Assert.True(reopened.FindControl<RadioButton>("NetJoinRadio")!.IsChecked);
            Assert.Equal("127.0.0.1:5010", reopened.FindControl<TextBox>("EthernetTargetBox")!.Text);
        }
        finally
        {
            reopened.Close();
        }
    }

    [AvaloniaFact]
    public void ThePictureChangesWithTheChoice()
    {
        var window = Open();
        try
        {
            TextBlock title = window.FindControl<TextBlock>("NetTargetTitle")!;
            TextBlock detail = window.FindControl<TextBlock>("NetTargetDetail")!;
            Border gap = window.FindControl<Border>("NetCableMiddle")!;

            Assert.Equal("Nothing", title.Text);
            Assert.Equal("cable unplugged", detail.Text);
            Assert.Equal(0, gap.Opacity);

            string[] titles = { "Nothing", "Your real network", "Other emulators", "Other emulators", "Other emulators" };
            string[] details =
            {
                "cable unplugged", "router, other PCs, internet", "private network, joined",
                "private network, started here", "private network on this LAN"
            };
            for (int i = Radios.Length - 1; i >= 0; i--)
            {
                Pick(window, Radios[i]);
                Assert.Equal(titles[i], title.Text);
                Assert.Equal(details[i], detail.Text);
                Assert.Equal(i == 0 ? 0 : 1, gap.Opacity);
            }
        }
        finally
        {
            window.Close();
        }
    }

    /// <summary>Renders the tab in the dark and the light theme, with a private network chosen
    /// and Advanced open, for a person to look at. The picture's boxes use the theme's section
    /// colour, never a fixed one.</summary>
    [AvaloniaFact]
    public void TheTabIsDrawnInTheThemesColours()
    {
        ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
        string[] names = { "preferences-emulators-dark", "preferences-emulators-light" };
        for (int t = 0; t < themes.Length; t++)
        {
            ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
            var window = Open();
            try
            {
                Pick(window, "NetJoinRadio");
                window.FindControl<Button>("EmulatorsAdvancedButton")!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                Dispatcher.UIThread.RunJobs();

                Border box = window.FindControl<Border>("NetTargetBox")!;
                Assert.True(box.IsEffectivelyVisible);
                Assert.Equal(window.FindResource("SectionBackgroundBrush"), box.Background);
                Assert.Equal(window.FindResource("AccentBrush"), box.BorderBrush);

                using RenderedScreenshot shot = RenderedScreenshot.CaptureWindow(window.Host, names[t], saveZoom: 1)!;
                Assert.NotNull(shot);
            }
            finally
            {
                window.Close();
            }
        }
    }

    private void AssertSaved(Opened window, bool enabled, EthernetMappingMode mode, string target, string spec)
    {
        // Nothing applies until Save (UI style guide section 4).
        window.Save();
        var tm = ThemeManager.Instance;
        Assert.Equal(enabled, tm.EthernetEnabled);
        Assert.Equal(mode, tm.EthernetMapping);
        Assert.Equal(target, tm.EthernetTarget);
        Assert.Equal(spec, tm.BuildEthernetSpec());
        Assert.Equal(EthernetMappingSpec.Build(enabled, mode, target), spec);

        string saved = File.ReadAllText(_prefsFile);
        Assert.Contains("eth-enabled=" + enabled, saved, StringComparison.Ordinal);
        Assert.Contains("eth-mapping=" + (int)mode, saved, StringComparison.Ordinal);
        Assert.Contains("eth-target=" + target, saved, StringComparison.Ordinal);
    }

    private static void Pick(Opened window, string radio)
    {
        window.FindControl<RadioButton>(radio)!.IsChecked = true;
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>Type into the value box and leave it, which is when the tab notes the change.</summary>
    private static void Type(TextBox box, string text)
    {
        box.Text = text;
        // The real event type: the main window around the tab listens for lost focus too.
        box.RaiseEvent(new global::Avalonia.Input.FocusChangedEventArgs(global::Avalonia.Input.InputElement.LostFocusEvent));
        Dispatcher.UIThread.RunJobs();
    }

    /// <summary>The Settings tab open in a main window, on its Emulators section.</summary>
    private static Opened Open()
    {
        var (window, view) = SettingsTabHost.Open();
        var opened = new Opened(window, view);
        TabItem tab = FindTab(opened, "Emulators")!;
        tab.IsSelected = true;
        Dispatcher.UIThread.RunJobs();
        return opened;
    }

    /// <summary>
    /// The main window and its Settings tab. Until 2 December 2026 these tests opened a
    /// Preferences window; the controls are now found in the tab's content.
    /// </summary>
    private sealed class Opened
    {
        public Opened(Window host, PreferencesView view)
        {
            Host = host;
            View = view;
        }

        public Window Host { get; }

        public PreferencesView View { get; }

        public T? FindControl<T>(string name) where T : Control => View.FindControl<T>(name);

        public object? FindResource(object key) => View.FindResource(key);

        /// <summary>Writes the tab's choices, as the Save button does, and checks it worked.</summary>
        public void Save() => Assert.True(View.Save());

        public void Close() => Host.Close();
    }

    private static TabItem? FindTab(Opened window, string header) => FindTab(window.View, header);

    private static TabItem? FindTab(Control window, string header)
    {
        var pending = new List<Visual> { window };
        for (int i = 0; i < pending.Count; i++)
        {
            if (pending[i] is TabControl tabs)
            {
                for (int t = 0; t < tabs.ItemCount; t++)
                {
                    if (tabs.Items[t] is TabItem tab && (string?)tab.Header == header) return tab;
                }

                return null;
            }

            pending.AddRange(global::Avalonia.VisualTree.VisualExtensions.GetVisualChildren(pending[i]));
        }

        return null;
    }
}
