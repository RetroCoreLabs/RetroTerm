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
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Commands;

/// <summary>
/// Tests for SENDKEY: named TDV keys resolve through the key registry and send the
/// mode-correct escape sequence.
/// </summary>
public class SendKeyCommandTests : IDisposable
{
    private readonly CommandRegistry _registry;
    private TerminalSession? _session;
    private readonly InMemoryConnection _connection = new();

    public SendKeyCommandTests()
    {
        _registry = new CommandRegistry();
        _registry.Register(new SendKeyCommand());
    }

    public void Dispose()
    {
        _session?.Dispose();
    }

    private async Task<TerminalSession> ConnectAsync(Core.Terminal.Emulators.TerminalEmulatorBase emulator)
    {
        _session = new TerminalSession(emulator, "SendKeyTest");
        await _session.ConnectAsync(_connection);
        return _session;
    }

    [Fact]
    public async Task SendKey_Hjelp_SendsExtendedSequence()
    {
        var session = await ConnectAsync(new TDV2200Emulator(80, 24));

        var result = await _registry.ExecuteAsync("SENDKEY", session,
            new CommandArgs().Set("key", "HJELP"), TestContext.Current.CancellationToken);

        Assert.True(result.Success, result.Error);
        // HJELP is grid G53, extended sequence ESC [ 46 _
        Assert.Equal("\x1b[46_", _connection.GetLastSentAsString());
        Assert.Contains("ESC", result.Output); // escaped rendering in the transcript
    }

    /// <summary>
    /// SENDKEY with ctrl presses Ctrl and the key, so a script can press Ctrl+CLEAR (keyboard code FBh,
    /// F54 with Ctrl on the 4580): on the 9 S it sends nothing and puts out lamps 1 to 3 with Clear Lamps
    /// Both, lamp 4 never (measured 23 December 2026, docs\spec\TDV1200\ROM\measured-open-cases-2026-12-23.txt,
    /// case 5; BUGS.md B81).
    /// </summary>
    [Fact]
    public async Task SendKey_CtrlClear_SendsNothingAndPutsOutLampsOneToThree()
    {
        var emulator = new TDV2200Emulator(80, 24);
        var session = await ConnectAsync(emulator);
        _connection.SimulateReceive(System.Text.Encoding.ASCII.GetBytes("\x1b[1;2;3;4S"));
        await session.FlushAsync();
        _connection.ClearSentData();
        Assert.NotEqual(TDVMessageLampState.Off, emulator.MessageLEDs.GetState(1));

        var result = await _registry.ExecuteAsync("SENDKEY", session,
            new CommandArgs().Set("key", "F54").Set("ctrl", "true"), TestContext.Current.CancellationToken);
        await session.FlushAsync();

        Assert.True(result.Success, result.Error);
        Assert.Empty(_connection.GetSentData());
        Assert.Equal(TDVMessageLampState.Off, emulator.MessageLEDs.GetState(1));
        Assert.Equal(TDVMessageLampState.Off, emulator.MessageLEDs.GetState(2));
        Assert.Equal(TDVMessageLampState.Off, emulator.MessageLEDs.GetState(3));
        Assert.NotEqual(TDVMessageLampState.Off, emulator.MessageLEDs.GetState(4));
    }

    [Fact]
    public async Task SendKey_ByGridPosition_Works()
    {
        var session = await ConnectAsync(new TDV2200Emulator(80, 24));

        var result = await _registry.ExecuteAsync("SENDKEY", session,
            new CommandArgs().Set("key", "G53"), TestContext.Current.CancellationToken);

        Assert.True(result.Success, result.Error);
        Assert.Equal("\x1b[46_", _connection.GetLastSentAsString());
    }

    [Fact]
    public async Task SendKey_UnknownKey_FailsWithGuidance()
    {
        var session = await ConnectAsync(new TDV2200Emulator(80, 24));

        var result = await _registry.ExecuteAsync("SENDKEY", session,
            new CommandArgs().Set("key", "NOSUCHKEY"), TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Contains("unknown TDV key", result.Error);
        Assert.Empty(_connection.GetSentData());
    }

    [Fact]
    public async Task SendKey_OnVt100_ATdvNameIsAnUnknownVtKeyAndSendsNothing()
    {
        // VT terminals have key names now (VT.PF1, VT.UP, ...; VtNamedKeyMatchesKeyPressTests
        // checks every one). A TDV legend is not one of them.
        var session = await ConnectAsync(new VT100Emulator(80, 24));

        var result = await _registry.ExecuteAsync("SENDKEY", session,
            new CommandArgs().Set("key", "HJELP"), TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Contains("unknown VT key", result.Error);
        Assert.Empty(_connection.GetSentData());
    }

    [Fact]
    public async Task SendKey_OnVt100_Pf1SendsSs3P()
    {
        var session = await ConnectAsync(new VT100Emulator(80, 24));

        var result = await _registry.ExecuteAsync("SENDKEY", session,
            new CommandArgs().Set("key", "VT.PF1"), TestContext.Current.CancellationToken);

        Assert.True(result.Success, result.Error);
        // VT420 Programmer Reference, Table 3-4: PF1 is SS3 P.
        Assert.Equal("\x1bOP", _connection.GetLastSentAsString());
    }
}
