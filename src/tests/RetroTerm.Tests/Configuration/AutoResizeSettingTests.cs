//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ModelContextProtocol.Protocol;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Protocols.Net;
using RetroTerm.Core.Scripting;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Mcp;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Configuration;

/// <summary>
/// The per-connection Auto resize setting (Ronny, 24 November 2026: "for 3270, the size is a
/// setting. for some screens, like xterm and maybe others the host can ask for size we can allow
/// auto resize, but then that is a checkbox in the connection setup"): who is offered it, the
/// auto_resize argument on CONNECT, CONNSAVE and terminal_open, what CONNSHOW prints, and the
/// telnet NAWS bytes a resize sends.
/// </summary>
/// <remarks>
/// The window's checkbox is in RetroTerm.Tests.Avalonia.AutoResizeCheckboxTests.
/// </remarks>
public sealed class AutoResizeSettingTests : IDisposable
{
    private readonly string _configPath;
    private readonly string _scriptsPath;
    private readonly ConfigurationManager _manager;
    private readonly CommandRegistry _registry;
    private readonly TerminalSession _session;
    private ConnectionFactory.ConnectionParameters? _lastParameters;

    public AutoResizeSettingTests()
    {
        // A configuration file of its own in %TEMP%, never the user's real one.
        _configPath = Path.Combine(Path.GetTempPath(), "RetroTermAutoResize-" + Guid.NewGuid().ToString("N") + ".json");
        _scriptsPath = Path.Combine(Path.GetTempPath(), "RetroTermAutoResize-" + Guid.NewGuid().ToString("N"));
        _manager = new ConfigurationManager(_configPath);
        _registry = new CommandRegistry();
        ConnectionCommands.RegisterAll(_registry, _manager, p =>
        {
            _lastParameters = p;
            return new InMemoryConnection();
        });
        _session = new TerminalSession(new VT100Emulator(80, 24), "AutoResizeCommands");
    }

    public void Dispose()
    {
        _session.Dispose();
        if (File.Exists(_configPath))
        {
            File.Delete(_configPath);
        }
        if (Directory.Exists(_scriptsPath))
        {
            Directory.Delete(_scriptsPath, recursive: true);
        }
    }

    [Fact]
    public void OnlyATerminalWhoseSizeTheHostCanBeToldIsOfferedIt()
    {
        Assert.True(TerminalSizeChoices.OffersAutoResize("VT100"));
        Assert.True(TerminalSizeChoices.OffersAutoResize("XTERM"));

        Assert.False(TerminalSizeChoices.OffersAutoResize("TDV2200"));
        Assert.False(TerminalSizeChoices.OffersAutoResize("TEK4014"));
        Assert.False(TerminalSizeChoices.OffersAutoResize("IBM-3278-2"));
        Assert.False(TerminalSizeChoices.OffersAutoResize("IBM-3278-5"));
        Assert.False(TerminalSizeChoices.OffersAutoResize(ConnectionFactory.Ibm3287));
        Assert.False(TerminalSizeChoices.OffersAutoResize(null));
    }

    [Fact]
    public void AFixedTerminalNeverFollowsTheWindowWhateverTheSettingSays()
    {
        var vt = EmulatorFactory.GetProfile("VT100");
        var tdv = EmulatorFactory.GetProfile("TDV2200");

        Assert.True(TerminalSizeChoices.FollowsWindow(vt, null));
        Assert.True(TerminalSizeChoices.FollowsWindow(vt, true));
        Assert.False(TerminalSizeChoices.FollowsWindow(vt, false));

        Assert.False(TerminalSizeChoices.FollowsWindow(tdv, null));
        Assert.False(TerminalSizeChoices.FollowsWindow(tdv, true));
    }

    [Fact]
    public async Task ConnSaveStoresItAndConnShowPrintsIt()
    {
        var save = await _registry.ExecuteAsync("CONNSAVE", _session,
            new CommandArgs().Set("name", "x").Set("host", "h").Set("emulator", "XTERM").Set("auto_resize", "false"),
            TestContext.Current.CancellationToken);
        Assert.True(save.Success, save.Error);
        Assert.False(ConnectionCommands.FindByName(_manager, "x")!.FollowWindowSize);

        var show = await _registry.ExecuteAsync("CONNSHOW", _session, new CommandArgs().Set("name", "x"), TestContext.Current.CancellationToken);
        Assert.Contains("auto resize: no\n", show.Output, StringComparison.Ordinal);

        // Turned on again on an update; and a connection that never said shows the default.
        var update = await _registry.ExecuteAsync("CONNSAVE", _session,
            new CommandArgs().Set("name", "x").Set("auto_resize", "yes"), TestContext.Current.CancellationToken);
        Assert.True(update.Success, update.Error);
        Assert.True(ConnectionCommands.FindByName(_manager, "x")!.FollowWindowSize);

        await _registry.ExecuteAsync("CONNSAVE", _session, new CommandArgs().Set("name", "plain").Set("host", "h"), TestContext.Current.CancellationToken);
        Assert.Null(ConnectionCommands.FindByName(_manager, "plain")!.FollowWindowSize);
        var showPlain = await _registry.ExecuteAsync("CONNSHOW", _session, new CommandArgs().Set("name", "plain"), TestContext.Current.CancellationToken);
        Assert.Contains("auto resize: yes (the terminal's default)\n", showPlain.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConnSaveRefusesItForATdvAndForA3270ByName()
    {
        var tdv = await _registry.ExecuteAsync("CONNSAVE", _session,
            new CommandArgs().Set("name", "t").Set("host", "h").Set("emulator", "TDV2200").Set("auto_resize", "true"),
            TestContext.Current.CancellationToken);
        Assert.False(tdv.Success);
        Assert.Contains("auto_resize", tdv.Error, StringComparison.Ordinal);
        Assert.Contains("TDV2200", tdv.Error, StringComparison.Ordinal);
        Assert.Null(ConnectionCommands.FindByName(_manager, "t"));

        var ibm = await _registry.ExecuteAsync("CONNSAVE", _session,
            new CommandArgs().Set("name", "i").Set("host", "h").Set("protocol", "TN3270").Set("auto_resize", "true"),
            TestContext.Current.CancellationToken);
        Assert.False(ibm.Success);
        Assert.Contains("auto_resize", ibm.Error, StringComparison.Ordinal);

        var tdvShow = await _registry.ExecuteAsync("CONNSAVE", _session,
            new CommandArgs().Set("name", "t2").Set("host", "h").Set("emulator", "TDV2200"), TestContext.Current.CancellationToken);
        Assert.True(tdvShow.Success, tdvShow.Error);
        var show = await _registry.ExecuteAsync("CONNSHOW", _session, new CommandArgs().Set("name", "t2"), TestContext.Current.CancellationToken);
        Assert.Contains("auto resize: no (this terminal keeps its own screen size)\n", show.Output, StringComparison.Ordinal);
    }

    [Fact]
    public async Task ConnectSetsItOnTheSessionFromTheArgumentOrTheStoredConnection()
    {
        using var session = new TerminalSession(new VT100Emulator(80, 24), "AutoResize");

        var adHoc = await _registry.ExecuteAsync("CONNECT", session,
            new CommandArgs().Set("host", "h").Set("auto_resize", "off"), TestContext.Current.CancellationToken);
        Assert.True(adHoc.Success, adHoc.Error);
        Assert.False(session.AutoResize);
        Assert.False(_lastParameters!.FollowWindowSize);
        await _registry.ExecuteAsync("DISCONNECT", session, CommandArgs.Empty, TestContext.Current.CancellationToken);

        // A stored connection brings its own setting (HostConfiguration.ToConnectionParameters
        // did not carry it before 28 November 2026).
        await _manager.AddAsync(new HostConfiguration { Name = "stored", Host = "h", Port = 23, EmulatorType = "VT100", FollowWindowSize = true });
        var stored = await _registry.ExecuteAsync("CONNECT", session, new CommandArgs().Set("name", "stored"), TestContext.Current.CancellationToken);
        Assert.True(stored.Success, stored.Error);
        Assert.True(session.AutoResize);
    }

    [Fact]
    public async Task ConnectRefusesItOnATdvTab()
    {
        using var session = new TerminalSession(new RetroTerm.Core.Terminal.Emulators.TDV.TDV2200Emulator(80, 25), "AutoResizeTdv");

        var result = await _registry.ExecuteAsync("CONNECT", session,
            new CommandArgs().Set("host", "h").Set("auto_resize", "true"), TestContext.Current.CancellationToken);

        Assert.False(result.Success);
        Assert.Contains("auto_resize", result.Error, StringComparison.Ordinal);
        Assert.False(session.IsConnected);
    }

    [Fact]
    public async Task TerminalOpenTakesItForAVtAndRefusesItForA3270()
    {
        using var sessions = new InProcessSessionHost(_ => new InMemoryConnection());
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);
        var provider = new RetroTermToolProvider(sessions, registry, new ScriptLibrary(_scriptsPath), _manager);

        var open = await provider.CallToolAsync("terminal_open",
            Args(("host", "127.0.0.1"), ("auto_resize", false)), TestContext.Current.CancellationToken);
        Assert.NotEqual(true, open.IsError);
        var list = sessions.ListSessions();
        Assert.Single(list);
        Assert.False(sessions.GetSession(list[0].Id)!.AutoResize);

        var refused = await provider.CallToolAsync("terminal_open",
            Args(("protocol", "tn3270"), ("host", "127.0.0.1"), ("auto_resize", true)), TestContext.Current.CancellationToken);
        Assert.True(refused.IsError);
        Assert.Contains("auto_resize", Assert.IsType<TextContentBlock>(refused.Content[0]).Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task AResizeSendsNawsOnlyAfterTheServerAskedAndAfterTheWill()
    {
        using var listener = new TcpListener(IPAddress.Loopback, 0);
        listener.Start();
        int port = ((IPEndPoint)listener.LocalEndpoint).Port;

        using var session = new TerminalSession(new VT100Emulator(80, 24), "Naws");
        var connection = new TelnetConnection("127.0.0.1", port);
        Task<TcpClient> accepting = listener.AcceptTcpClientAsync(TestContext.Current.CancellationToken).AsTask();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        using TcpClient server = await accepting.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        NetworkStream wire = server.GetStream();
        var received = new List<byte>();

        // Resized before the server has asked: RFC 1073 has nothing sent yet.
        await session.ResizeAsync(100, 30);

        // The server asks. The answer is IAC WILL NAWS and THEN the size, which is the size the
        // window gave above, not the one the session started at.
        await wire.WriteAsync(new byte[] { 0xFF, 0xFD, 31 }, TestContext.Current.CancellationToken);
        byte[] agreed = { 0xFF, 0xFB, 31, 0xFF, 0xFA, 31, 0, 100, 0, 30, 0xFF, 0xF0 };
        await ReadUntilAsync(wire, received, agreed);
        Assert.Equal(-1, IndexOf(received, new byte[] { 0xFF, 0xFA, 31 }, 0, IndexOf(received, agreed)));

        // Agreed: a resize now sends the new size at once.
        received.Clear();
        await session.ResizeAsync(132, 40);
        await ReadUntilAsync(wire, received, new byte[] { 0xFF, 0xFA, 31, 0, 132, 0, 40, 0xFF, 0xF0 });

        await session.DisconnectAsync();
    }

    // Reads from the wire until the bytes contain wanted, or fails after ten seconds. The bytes
    // cross a real socket, so the read itself is the signal waited on.
    private static async Task ReadUntilAsync(NetworkStream wire, List<byte> received, byte[] wanted)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(TestContext.Current.CancellationToken);
        timeout.CancelAfter(TimeSpan.FromSeconds(10));
        var buffer = new byte[256];
        while (IndexOf(received, wanted) < 0)
        {
            int n = await wire.ReadAsync(buffer, timeout.Token);
            Assert.True(n > 0, "the client closed the connection");
            for (int i = 0; i < n; i++)
            {
                received.Add(buffer[i]);
            }
        }
    }

    private static int IndexOf(List<byte> data, byte[] wanted, int start = 0, int end = -1)
    {
        int last = (end < 0 ? data.Count : end) - wanted.Length;
        for (int i = start; i <= last; i++)
        {
            bool match = true;
            for (int j = 0; j < wanted.Length; j++)
            {
                if (data[i + j] != wanted[j])
                {
                    match = false;
                    break;
                }
            }
            if (match)
            {
                return i;
            }
        }
        return -1;
    }

    private static Dictionary<string, JsonElement> Args(params (string Name, object Value)[] pairs)
    {
        var args = new Dictionary<string, JsonElement>();
        for (int i = 0; i < pairs.Length; i++)
        {
            args[pairs[i].Name] = JsonSerializer.SerializeToElement(pairs[i].Value);
        }
        return args;
    }
}
