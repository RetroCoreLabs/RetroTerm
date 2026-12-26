//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading.Tasks;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;

namespace RetroTerm.Tests.Commands;

/// <summary>
/// A desktop behind the ui.* commands for tests that only register them and never run one.
/// Every call fails loudly, so a test that does run one by mistake cannot pass on a made-up answer.
/// </summary>
internal sealed class UnusedUiHost : IUiHost
{
    public Task<CommandResult> DescribeAsync() => throw new InvalidOperationException("never asked");

    public Task<CommandResult> SwitchTabAsync(string tab) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> PopOutAsync(string? tab) => throw new InvalidOperationException("never asked");
    public Task<CommandResult> TektronixWindowAsync(string? tab, bool open) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> PutBackAsync(string? tab) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> SetThemeAsync(string theme) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> PlaceWindowAsync(string window, int? x, int? y, int? width, int? height) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> OpenToolAsync(string tool) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> CloseToolAsync(string tool) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> DockToolAsync(string tool) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> UndockToolAsync(string tool) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> SetKeyboardCaptureAsync(bool capture) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> AttachVirtualKeyboardAsync() => throw new InvalidOperationException("never asked");

    public Task<CommandResult> SettingsAsync(string action) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> OpenSettingsSectionAsync(string section) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> ListDialogsAsync() => throw new InvalidOperationException("never asked");

    public Task<CommandResult> PressDialogButtonAsync(string words) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> SidePanelAsync(string state) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> OpenSavedConnectionAsync(string name) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> OpenAnotherConnectionAsync(string name) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> EditSavedConnectionAsync(string name) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> SetThemeModeAsync(string mode) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> SetColouredIconsAsync(bool coloured) => throw new InvalidOperationException("never asked");
    public Task<CommandResult> ListPrintersAsync() => throw new InvalidOperationException("never asked");
    public Task<CommandResult> ListPrinterJobsAsync() => throw new InvalidOperationException("never asked");
    public Task<CommandResult> SwitchPrinterAsync(string name, bool on) => throw new InvalidOperationException("never asked");
    public Task<CommandResult> SetPrinterAddressAsync(string name, string host, int port) => throw new InvalidOperationException("never asked");

    public Task<CommandResult> SetTabStyleAsync(string style) => throw new InvalidOperationException("never asked");
}
