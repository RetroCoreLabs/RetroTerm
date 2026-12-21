//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using Avalonia.Controls;
using Avalonia.Headless.XUnit;

using RetroTerm.Core.Protocols;
using RetroTerm.Desktop.Views;

using Xunit;

namespace RetroTerm.Tests.Avalonia;

/// <summary>
/// Quick Connect never sends a telnet keepalive (Ronny, 21 December 2026: "quick connect should
/// ALWAYS be default off"; the telnet on an ND machine does not like the NOPs). The dialog sets it
/// itself, so it holds whatever TelnetKeepalive.DefaultSeconds is.
/// </summary>
[Collection("Avalonia")]
public class QuickConnectKeepaliveTests
{
    [AvaloniaFact]
    public void QuickConnectToTelnetHasNoKeepalive()
    {
        QuickConnectWindow.ForgetLastUsed();
        var window = new QuickConnectWindow();
        window.FindControl<TextBox>("HostBox")!.Text = "nd.lab";
        window.FindControl<ComboBox>("EmulatorBox")!.SelectedItem = "TDV2200";

        ConnectionFactory.ConnectionParameters? parameters = window.BuildParameters(out string? error);

        Assert.Null(error);
        Assert.NotNull(parameters);
        Assert.Equal(ConnectionFactory.ProtocolType.Telnet, parameters!.Protocol);
        Assert.Equal(TelnetKeepalive.Off, parameters.KeepaliveSeconds);
    }
}
