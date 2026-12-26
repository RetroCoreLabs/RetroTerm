//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using RetroTerm.Core.Protocols;
using RetroTerm.Desktop.Helpers;
using RetroTerm.Desktop.Themes;
using RetroTerm.Desktop.Views;
using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Quick Connect - the form that asks where to go and goes there.
/// </summary>
/// <remarks>
/// <para><b>What it used to be</b></para>
/// A search box over the SAVED connections, which is what Manage Connections is for. So the window
/// could not do the one thing its name promises: reach something that is not saved. Replaced on
/// 25 August 2026 at Ronny's request - "it should be a ui where it asks for what to connect to,
/// protocol, emulator and then connect. no load/save".
/// <para><b>What these tests can and cannot say</b></para>
/// They drive the real window and read the parameters it would hand back, so they cover every rule
/// about what the form MEANS. Whether the layout reads well on his monitor is not something a test
/// can answer and is not claimed here.
/// </remarks>
[Collection("Avalonia")]
public class QuickConnectWindowTests
{
    /// <summary>
    /// A fresh window with nothing remembered from an earlier one.
    /// </summary>
    /// <returns>
    /// The window.
    /// </returns>
    /// <remarks>
    /// The dialog remembers the last address for the life of the process, which is a convenience in
    /// the app and a way for one test to change another's answer. Cleared every time.
    /// </remarks>
    private static QuickConnectWindow FreshWindow()
    {
        // CLOSE WHAT EARLIER TESTS LEFT OPEN FIRST. Every Quick Connect window listens to
        // SerialPortList from its constructor until it is closed, and SerialPortList is one for
        // the whole process: while any window listens, a new one joins without the ports being
        // read again, so the watcher's last list is whatever an earlier test (or, with no fake
        // ports, this PC's real COM ports) left there. A test that then changed the ports to that
        // same list got no event, and APortPluggedInOrPulledOutShowsUpWithoutOpeningTheWindowAgain
        // failed depending on which tests ran before it (26 December 2026). Closed here, on the
        // test's own UI thread, every test starts with no window listening.
        for (int i = 0; i < OpenWindows.Count; i++)
        {
            OpenWindows[i].Close();
        }

        OpenWindows.Clear();
        QuickConnectWindow.ForgetLastUsed();
        var window = new QuickConnectWindow();
        OpenWindows.Add(window);
        return window;
    }

    // A window a test made itself, added to the ones the next test closes.
    private static QuickConnectWindow Tracked(QuickConnectWindow window)
    {
        OpenWindows.Add(window);
        return window;
    }

    // Every window FreshWindow made, so the next test can close the ones left open.
    private static readonly System.Collections.Generic.List<QuickConnectWindow> OpenWindows = new();

    /// <summary>
    /// Types an address into the form.
    /// </summary>
    /// <param name="window">
    /// The window to type into.
    /// </param>
    /// <param name="text">
    /// What to type.
    /// </param>
    private static void TypeAddress(QuickConnectWindow window, string text)
    {
        var hostBox = window.FindControl<TextBox>("HostBox");
        Assert.NotNull(hostBox);
        hostBox!.Text = text;
    }

    /// <summary>
    /// Picks a protocol by its position in the dropdown.
    /// </summary>
    /// <param name="window">
    /// The window to change.
    /// </param>
    /// <param name="protocol">
    /// The protocol to pick.
    /// </param>
    private static void ChooseProtocol(QuickConnectWindow window,
        ConnectionFactory.ProtocolType protocol)
    {
        var protocolBox = window.FindControl<ComboBox>("ProtocolBox");
        Assert.NotNull(protocolBox);

        var names = (string[])protocolBox!.ItemsSource!;
        for (int i = 0; i < names.Length; i++)
        {
            if (names[i] == protocol.ToString())
            {
                protocolBox.SelectedIndex = i;
                return;
            }
        }

        Assert.Fail("the protocol " + protocol + " is not offered in the dropdown");
    }

    [AvaloniaFact]
    public void ItOpensAsAFormRatherThanAListOfSavedConnections()
    {
        // The whole point of the change. If a list ever comes back, this is the test that says so.
        var window = FreshWindow();

        Assert.NotNull(window.FindControl<TextBox>("HostBox"));
        Assert.NotNull(window.FindControl<ComboBox>("ProtocolBox"));
        Assert.NotNull(window.FindControl<ComboBox>("EmulatorBox"));
        Assert.Null(window.FindControl<ListBox>("ConnectionsListBox"));
    }

    [AvaloniaFact]
    public void EveryEmulatorTheProgramHasIsOffered()
    {
        // Read from the factory rather than a written-out list, so a terminal added later shows up
        // here without anybody remembering this window exists.
        var window = FreshWindow();
        var emulatorBox = window.FindControl<ComboBox>("EmulatorBox");

        Assert.Equal(RetroTerm.Core.Configuration.EmulatorFactory.AvailableEmulators,
            emulatorBox!.ItemsSource);
    }

    [AvaloniaFact]
    public void AHostAndTheDefaultPortAreEnoughToConnect()
    {
        var window = FreshWindow();
        TypeAddress(window, "localhost");

        var parameters = window.BuildParameters(out string? error);

        Assert.Null(error);
        Assert.NotNull(parameters);
        Assert.Equal(ConnectionFactory.ProtocolType.Telnet, parameters!.Protocol);
        Assert.Equal("localhost", parameters.Host);
        Assert.Equal(23, parameters.Port);
    }

    [AvaloniaFact]
    public void APortTypedIntoTheAddressWins()
    {
        // What somebody means when they paste "machine:2323" - the more specific thing beats the
        // box that was filled in for them.
        var window = FreshWindow();
        TypeAddress(window, "127.0.0.1:2323");

        var parameters = window.BuildParameters(out _);

        Assert.Equal("127.0.0.1", parameters!.Host);
        Assert.Equal(2323, parameters.Port);
    }

    [AvaloniaFact]
    public void ChoosingSshMovesThePortToTwentyTwo()
    {
        var window = FreshWindow();
        ChooseProtocol(window, ConnectionFactory.ProtocolType.SSH);

        var portBox = window.FindControl<TextBox>("PortBox");

        Assert.Equal("22", portBox!.Text);
    }

    [AvaloniaFact]
    public void APortTypedByHandSurvivesChangingTheProtocol()
    {
        // The kind of helpfulness that makes a form untrustworthy: silently replacing a number
        // somebody chose because they then touched a dropdown.
        var window = FreshWindow();
        var portBox = window.FindControl<TextBox>("PortBox");
        portBox!.Text = "2323";

        ChooseProtocol(window, ConnectionFactory.ProtocolType.SSH);

        Assert.Equal("2323", portBox.Text);
    }

    [AvaloniaFact]
    public void SshAsksForAUsernameAndRefusesWithoutOne()
    {
        var window = FreshWindow();
        ChooseProtocol(window, ConnectionFactory.ProtocolType.SSH);
        TypeAddress(window, "ubuntu18lts.hackercorp.no");

        Assert.True(window.FindControl<Grid>("CredentialsPanel")!.IsVisible,
            "SSH is the one protocol here that cannot start without a username, so the fields have "
            + "to be on screen");

        var parameters = window.BuildParameters(out string? error);

        Assert.Null(parameters);
        Assert.Contains("username", error!, System.StringComparison.OrdinalIgnoreCase);
    }

    [AvaloniaFact]
    public void TelnetDoesNotAskForCredentials()
    {
        var window = FreshWindow();

        Assert.False(window.FindControl<Grid>("CredentialsPanel")!.IsVisible);
    }

    // Opens the form on Serial on a computer with the ports given, then puts the real list back.
    private static void WithPorts(string[] ports, System.Action<QuickConnectWindow> test)
    {
        SerialPortList.SourceForTesting = () => ports;
        QuickConnectWindow? window = null;
        try
        {
            window = FreshWindow();
            ChooseProtocol(window, ConnectionFactory.ProtocolType.Serial);
            test(window);
        }
        finally
        {
            // CLOSE IT. An open Quick Connect window keeps listening to SerialPortList, which is
            // one for the whole process, and while anything listens the watcher does not read
            // the ports again for the next window. Left open, this window left the watcher's last
            // list at whatever ports this test used, and a later test that changed the ports to
            // that same list got no event: APortPluggedInOrPulledOutShowsUpWithoutOpeningTheWindowAgain
            // failed every time in its class and passed alone (26 December 2026).
            window?.Close();
            SerialPortList.SourceForTesting = null;
            QuickConnectWindow.ForgetLastUsed();
        }
    }

    [AvaloniaFact]
    public void APortPluggedInOrPulledOutShowsUpWithoutOpeningTheWindowAgain()
    {
        // Ronny, 17 December 2026: the list was read once, when the window opened.
        string[] ports = { "COM3" };
        SerialPortList.SourceForTesting = () => ports;
        try
        {
            var window = FreshWindow();
            ChooseProtocol(window, ConnectionFactory.ProtocolType.Serial);
            var box = window.FindControl<ComboBox>("SerialPortBox")!;
            Assert.Equal(new[] { "COM3" }, box.ItemsSource);

            // Let the watcher see the starting ports, as its timer would. It is one for the whole
            // process and only reads them when the FIRST listener joins; a window another test
            // left open anywhere in the run means it may still hold that test's list, and if that
            // list was COM3 and COM11 the change below would look like no change (26 December 2026).
            SerialPortList.CheckNow();
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();

            ports = new[] { "COM11", "COM3" };
            SerialPortList.CheckNow();
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(new[] { "COM3", "COM11" }, box.ItemsSource);
            Assert.Equal("COM3", box.SelectedItem);

            ports = new[] { "COM11" };
            SerialPortList.CheckNow();
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(new[] { "COM11" }, box.ItemsSource);

            // Closed, the window stops listening: a later change does not touch its list.
            window.Close();
            ports = new[] { "COM4" };
            SerialPortList.CheckNow();
            global::Avalonia.Threading.Dispatcher.UIThread.RunJobs();
            Assert.Equal(new[] { "COM11" }, box.ItemsSource);
        }
        finally
        {
            SerialPortList.SourceForTesting = null;
            QuickConnectWindow.ForgetLastUsed();
        }
    }

    [AvaloniaFact]
    public void ASerialLineOffersTheComputersPortsAndTheLineSettings()
    {
        WithPorts(new[] { "COM10", "COM3", "COM3" }, window =>
        {
            var ports = window.FindControl<ComboBox>("SerialPortBox")!;
            Assert.Equal(new[] { "COM3", "COM10" }, ports.ItemsSource);
            Assert.Equal("COM3", ports.SelectedItem);
            Assert.True(window.FindControl<Grid>("SerialPanel")!.IsVisible);
            Assert.False(window.FindControl<Grid>("NetworkPanel")!.IsVisible, "a serial line has no host and no port number");
            Assert.True(window.FindControl<Button>("ConnectBtn")!.IsEnabled);

            ports.SelectedItem = "COM10";
            window.FindControl<ComboBox>("BaudBox")!.SelectedItem = "115200";
            window.FindControl<ComboBox>("DataBitsBox")!.SelectedItem = "7";
            window.FindControl<ComboBox>("ParityBox")!.SelectedItem = "Even";
            window.FindControl<ComboBox>("StopBitsBox")!.SelectedItem = "2";
            window.FindControl<ComboBox>("FlowControlBox")!.SelectedItem = "RTS/CTS";
            var parameters = window.BuildParameters(out string? error);

            Assert.Null(error);
            Assert.Equal("COM10", parameters!.PortName);
            Assert.Equal(115200, parameters.BaudRate);
            Assert.Equal(7, parameters.DataBits);
            Assert.Equal(2, parameters.ParityValue);
            Assert.Equal(2, parameters.StopBitsValue);
            Assert.Equal(2, parameters.HandshakeValue);

            // The next window opens on the same port and settings.
            var second = Tracked(new QuickConnectWindow());
            Assert.Equal("COM10", second.FindControl<ComboBox>("SerialPortBox")!.SelectedItem);
            Assert.Equal("115200", second.FindControl<ComboBox>("BaudBox")!.SelectedItem);
        });
    }

    [AvaloniaFact]
    public void ASerialLineLeftAloneIs9600EightNoneOne()
    {
        WithPorts(new[] { "COM3" }, window =>
        {
            var parameters = window.BuildParameters(out _)!;
            Assert.Equal(9600, parameters.BaudRate);
            Assert.Equal(8, parameters.DataBits);
            Assert.Equal(0, parameters.ParityValue);
            Assert.Equal(1, parameters.StopBitsValue);
            Assert.Equal(0, parameters.HandshakeValue);
        });
    }

    [AvaloniaFact]
    public void WithNoSerialPortConnectIsGreyAndRefreshFindsOnePluggedInLater()
    {
        WithPorts(System.Array.Empty<string>(), window =>
        {
            var connect = window.FindControl<Button>("ConnectBtn")!;
            Assert.False(connect.IsEnabled);
            Assert.Null(window.BuildParameters(out string? error));
            Assert.Contains("serial port", error!);

            SerialPortList.SourceForTesting = () => new[] { "COM7" };
            window.FindControl<Button>("RefreshPortsBtn")!
                .RaiseEvent(new global::Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));

            Assert.Equal("COM7", window.FindControl<ComboBox>("SerialPortBox")!.SelectedItem);
            Assert.True(connect.IsEnabled);
        });
    }

    [AvaloniaFact]
    public void TheLinePrinterIsNotOffered()
    {
        // Ronny, 14 December 2026: a line printer belongs to a saved TN3270 connection and is
        // never something to connect to from here.
        var names = (string[])FreshWindow().FindControl<ComboBox>("ProtocolBox")!.ItemsSource!;

        Assert.Equal(new[] { "Telnet", "SSH", "Serial", "TN3270", "Gateway", "OpcomSimulator" }, names);
    }

    [AvaloniaTheory]
    [InlineData(ConnectionFactory.ProtocolType.Gateway)]
    [InlineData(ConnectionFactory.ProtocolType.OpcomSimulator)]
    public void AProtocolWithNoAddressAsksForNone(ConnectionFactory.ProtocolType protocol)
    {
        var window = FreshWindow();
        ChooseProtocol(window, protocol);

        Assert.False(window.FindControl<Grid>("NetworkPanel")!.IsVisible);
        Assert.False(window.FindControl<Grid>("SerialPanel")!.IsVisible);
        Assert.True(window.FindControl<TextBlock>("NoAddressText")!.IsVisible);
        Assert.True(window.FindControl<Button>("ConnectBtn")!.IsEnabled);
        Assert.Equal(protocol, window.BuildParameters(out _)!.Protocol);
    }

    [AvaloniaFact]
    public void TheProtocolIsAboveEverythingElseAndTheFormIsDrawnForEachOne()
    {
        // Drawn in the dark and the light theme; the pictures are in images/rendered.
        ThemeDefinition before = ThemeManager.Instance.CurrentTheme;
        try
        {
            WithPorts(new[] { "COM3", "COM11" }, window =>
            {
                window.Show();
                ConnectionFactory.ProtocolType[] protocols =
                {
                    ConnectionFactory.ProtocolType.Telnet, ConnectionFactory.ProtocolType.SSH,
                    ConnectionFactory.ProtocolType.Serial, ConnectionFactory.ProtocolType.Gateway,
                };
                ThemeDefinition[] themes = { BuiltInThemes.Dark, BuiltInThemes.Light };
                for (int t = 0; t < themes.Length; t++)
                {
                    ThemeManager.Instance.ApplyTheme(themes[t], persist: false);
                    for (int i = 0; i < protocols.Length; i++)
                    {
                        ChooseProtocol(window, protocols[i]);
                        using var shot = RenderedScreenshot.CaptureWindow(window,
                            "quick-connect-" + protocols[i].ToString().ToLowerInvariant() + (t == 0 ? "-dark" : "-light"));
                        Assert.NotNull(shot);

                        double protocolTop = Top(window, "ProtocolBox");
                        string details = protocols[i] switch
                        {
                            ConnectionFactory.ProtocolType.Serial => "SerialPanel",
                            ConnectionFactory.ProtocolType.Gateway => "NoAddressText",
                            _ => "NetworkPanel",
                        };
                        Assert.True(protocolTop < Top(window, details), details + " is above the protocol");
                        Assert.True(Top(window, details) < Top(window, "EmulatorBox"), details + " is below the emulator");
                    }
                }

                window.Close();
            });
        }
        finally
        {
            ThemeManager.Instance.ApplyTheme(before, persist: false);
        }
    }

    private static double Top(QuickConnectWindow window, string name)
        => window.FindControl<Control>(name)!.TranslatePoint(new global::Avalonia.Point(0, 0), window)!.Value.Y;

    [AvaloniaFact]
    public void AnEmptyAddressIsRefusedWithAReasonRatherThanSilently()
    {
        var window = FreshWindow();

        var parameters = window.BuildParameters(out string? error);

        Assert.Null(parameters);
        Assert.False(string.IsNullOrWhiteSpace(error));
    }

    [AvaloniaFact]
    public void ConnectIsGreyedOutUntilThereIsSomewhereToGo()
    {
        var window = FreshWindow();
        var connectBtn = window.FindControl<Button>("ConnectBtn");

        Assert.False(connectBtn!.IsEnabled);

        TypeAddress(window, "localhost");

        Assert.True(connectBtn.IsEnabled);
    }

    [AvaloniaFact]
    public void APortOutsideTheRangeIsRefused()
    {
        var window = FreshWindow();
        TypeAddress(window, "localhost");
        window.FindControl<TextBox>("PortBox")!.Text = "70000";

        var parameters = window.BuildParameters(out string? error);

        Assert.Null(parameters);
        Assert.Contains("65535", error!);
    }

    [AvaloniaFact]
    public void TheFormActuallyDraws()
    {
        // AND THE PNG GETS OPENED. Every assertion above is about what the form MEANS; none of them
        // would notice a control off the bottom of the window, a label the same colour as the
        // background, or two boxes on top of each other. Three defects in this project were found
        // exactly that way while every test was green.
        var window = FreshWindow();
        window.Show();

        var shot = RenderedScreenshot.CaptureWindow(window, "quick-connect-form");

        Assert.NotNull(shot);
        using (shot)
        {
            Assert.True(shot!.HasAnyPixelDifferentFrom(shot.PixelAt(0, 0)),
                "the whole window is one flat colour, so nothing was drawn at all");
        }
    }

    [AvaloniaFact]
    public void TheNextWindowOpensOnWhereYouJustWent()
    {
        // The one thing that outlives the dialog, and the reason it does: connecting twice to the
        // same machine should not mean typing it twice. It is memory, not a saved connection -
        // nothing reaches the disk.
        var first = FreshWindow();
        TypeAddress(first, "d100.lab:9010");
        Assert.NotNull(first.BuildParameters(out _));

        var second = Tracked(new QuickConnectWindow());

        Assert.Equal("d100.lab:9010", second.FindControl<TextBox>("HostBox")!.Text);
    }
}
