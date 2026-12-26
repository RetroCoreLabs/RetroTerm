//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading.Tasks;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Protocols.TelnetServer.Telnet;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators.TDV;
using RetroTerm.TestServer.App;
using Xunit;

namespace RetroTerm.Tests.TestServer;

/// <summary>
/// Two clients connected to ONE test server at the same time each keep their own menu.
/// </summary>
/// <remarks>
/// TelnetServer holds one TestServerApp for the whole process. Until 26 December 2026 the menu
/// level, the detected terminal type and the capability checker were fields of that one object,
/// so a second client connected at the same time shared the first one's menu: a key pressed by
/// one person moved the other person's menu. The state now hangs off each connection.
/// </remarks>
public sealed class TestServerAppTwoClientsTests : IAsyncDisposable
{
    private readonly TcpListener _server = new TcpListener(IPAddress.Loopback, 0);
    private readonly TestServerApp _app = new TestServerApp();
    private readonly Client _a = new Client();
    private readonly Client _b = new Client();

    /// <summary>
    /// Client A enters the Standard Tests menu; client B, connected at the same time, stays at the
    /// main menu.
    /// </summary>
    [Fact]
    public async Task AKeyFromOneClientDoesNotMoveTheOtherClientsMenu()
    {
        _server.Start();
        int port = ((IPEndPoint)_server.LocalEndpoint).Port;

        await ConnectAsync(_a, port);
        await ConnectAsync(_b, port);

        // Both clients are at the main menu, each on its own screen.
        await WaitForScreenAsync(_a, "=== Main Menu ===");
        await WaitForScreenAsync(_b, "=== Main Menu ===");

        // Client A presses 1: Standard Tests.
        await _a.Session!.SendInputAsync("1", TestContext.Current.CancellationToken);
        var deadline = DateTime.UtcNow.AddSeconds(10);
        while (_app.MenuLevelOf(_a.Server!) != MenuLevel.StandardTests && DateTime.UtcNow < deadline)
        {
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }

        Assert.Equal(MenuLevel.StandardTests, _app.MenuLevelOf(_a.Server!));
        Assert.Equal(MenuLevel.Main, _app.MenuLevelOf(_b.Server!));
    }

    private async Task ConnectAsync(Client client, int port)
    {
        client.Emulator = new TDV2215Emulator(80, 24);
        client.Session = new TerminalSession(client.Emulator, "RetroTerm");
        client.Connection = ConnectionFactory.CreateConnection(new ConnectionFactory.ConnectionParameters
        {
            Protocol = ConnectionFactory.ProtocolType.Telnet,
            Host = "127.0.0.1",
            Port = port,
            EmulatorType = "TDV2215"
        });

        var connect = client.Session.ConnectAsync(client.Connection);
        client.Tcp = await _server.AcceptTcpClientAsync(TestContext.Current.CancellationToken);
        client.Server = new TelnetSession(client.Tcp);
        await connect;
        await client.Server.Negotiator.SendInitialAsync();

        TelnetSession server = client.Server;
        client.Loop = Task.Run(async () =>
        {
            try
            {
                await _app.OnConnectedAsync(server);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"[TestServerAppTwoClientsTests] main loop ended: {ex.Message}");
            }
        });
    }

    // Reads the client's screen on its own session thread, until the text appears or ten seconds
    // pass; the caller's assert then says which.
    private static async Task WaitForScreenAsync(Client client, string text)
    {
        var deadline = DateTime.UtcNow.AddSeconds(10);
        string screen = string.Empty;
        while (DateTime.UtcNow < deadline)
        {
            screen = await client.Session!.RunOnSessionThreadAsync(() => ScreenText(client.Emulator!));
            if (screen.Contains(text, StringComparison.Ordinal))
            {
                return;
            }

            await Task.Delay(20, TestContext.Current.CancellationToken);
        }

        Assert.Fail($"the client's screen never showed \"{text}\":\n{screen}");
    }

    private static string ScreenText(TDV2215Emulator emulator)
    {
        var buffer = emulator.GetBuffer();
        var text = new StringBuilder();
        for (int row = 0; row < buffer.Height; row++)
        {
            for (int col = 0; col < buffer.Width; col++)
            {
                uint cp = buffer.GetCell(row, col).Codepoint;
                text.Append(cp == 0 ? ' ' : (char)cp);
            }

            text.Append('\n');
        }

        return text.ToString();
    }

    /// <inheritdoc />
    public async ValueTask DisposeAsync()
    {
        await _a.DisposeAsync();
        await _b.DisposeAsync();
        _server.Stop();
    }

    private sealed class Client : IAsyncDisposable
    {
        public TDV2215Emulator? Emulator { get; set; }

        public TerminalSession? Session { get; set; }

        public IConnection? Connection { get; set; }

        public TcpClient? Tcp { get; set; }

        public TelnetSession? Server { get; set; }

        public Task? Loop { get; set; }

        public async ValueTask DisposeAsync()
        {
            if (Session != null)
            {
                await Session.DisconnectAsync();
            }

            Connection?.Dispose();
            Tcp?.Close();
        }
    }
}
