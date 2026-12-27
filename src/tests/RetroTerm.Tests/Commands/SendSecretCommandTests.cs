//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Threading;
using System.Threading.Tasks;
using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Scripting;
using RetroTerm.Core.Session;
using RetroTerm.Ibm3270;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Commands;

/// <summary>
/// SENDSECRET and the ways a recorded password is kept (ScriptSecret; Ronny, 27 December 2026).
/// ScriptSecret.Prompt is one for the whole program, so these tests run one at a time and put it
/// back.
/// </summary>
[Collection("ScriptSecretPrompt")]
public sealed class SendSecretCommandTests
{
    // EW, WCC restore; an input field from column 1 with the cursor at its start.
    private static readonly byte[] InputScreen =
    {
        Command3270.EraseWrite, 0x02,
        Order3270.StartField, 0x40, Order3270.InsertCursor,
        0x40, 0x40, 0x40, 0x40, 0x40, 0x40,
        Order3270.StartField, 0x60,
    };

    private static async Task<TerminalSession> OpenAsync()
    {
        var session = new TerminalSession(new Ibm3270Emulator(), "Secret");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        connection.SimulateReceive(InputScreen);
        await session.FlushAsync();
        return session;
    }

    private static async Task<string> Row1(TerminalSession session)
    {
        await session.FlushAsync();
        CommandResult screen = await new ReadScreenCommand().ExecuteAsync(session, new CommandArgs(), TestContext.Current.CancellationToken);
        return (screen.Output ?? string.Empty).Split('\n')[0];
    }

    private static Task<CommandResult> Send(TerminalSession session, string name, string value)
    {
        return new SendSecretCommand().ExecuteAsync(session, new CommandArgs().Set(name, value), TestContext.Current.CancellationToken);
    }

    [Fact]
    public void Xor127IsEachUtf8ByteXor127ThenBase64()
    {
        // p X'70' and w X'77', each XOR X'7F': X'0F' X'08', which is "Dwg=" in base64.
        Assert.Equal("Dwg=", ScriptSecret.ProtectWithXor127("pw"));
        Assert.True(ScriptSecret.TryReadXor127("Dwg=", out string? back));
        Assert.Equal("pw", back);
        Assert.True(ScriptSecret.TryReadXor127(ScriptSecret.ProtectWithXor127("pæ$\""), out back));
        Assert.Equal("pæ$\"", back);
        Assert.False(ScriptSecret.TryReadXor127("not base64!", out _));
    }

    [Fact]
    public void OnWindowsAKeptPasswordReadsBackAndIsNotThePlainText()
    {
        Assert.SkipUnless(ScriptSecret.HasWindowsProtection, "Windows Data Protection is only on Windows");
        string stored = ScriptSecret.ProtectForWindows("pw");
        Assert.NotEqual(ScriptSecret.ProtectWithXor127("pw"), stored);
        Assert.True(ScriptSecret.TryReadWindows(stored, out string? back, out string? why), why);
        Assert.Equal("pw", back);
        Assert.False(ScriptSecret.TryReadWindows("AAAA", out _, out why));
        Assert.Contains("another Windows user or another computer", why);
    }

    [Fact]
    public async Task TheXor127FormTypesThePassword()
    {
        using TerminalSession session = await OpenAsync();
        CommandResult sent = await Send(session, "xor127", "Dwg=");
        Assert.True(sent.Success, sent.Error);
        Assert.StartsWith(" pw", await Row1(session));
    }

    [Fact]
    public async Task TheAskFormTypesWhatThePersonAnswersAndFailsWhenNobodyCanAnswer()
    {
        ISecretPrompt? before = ScriptSecret.Prompt;
        try
        {
            using TerminalSession session = await OpenAsync();
            var prompt = new FixedPrompt("ab");
            ScriptSecret.Prompt = prompt;
            CommandResult sent = await Send(session, "ask", "Password for TSO");
            Assert.True(sent.Success, sent.Error);
            Assert.Equal("Password for TSO", prompt.Asked);
            Assert.StartsWith(" ab", await Row1(session));

            ScriptSecret.Prompt = new FixedPrompt(null);
            CommandResult cancelled = await Send(session, "ask", "Password for TSO");
            Assert.False(cancelled.Success);
            Assert.Equal("SENDSECRET: the password was not given (Password for TSO)", cancelled.Error);

            ScriptSecret.Prompt = null;
            CommandResult nobody = await Send(session, "ask", "Password for TSO");
            Assert.False(nobody.Success);
            Assert.Contains("there is no window here to ask in", nobody.Error);
        }
        finally
        {
            ScriptSecret.Prompt = before;
        }
    }

    [Fact]
    public async Task ExactlyOneFormMustBeGivenAndTheErrorNeverHoldsThePassword()
    {
        using TerminalSession session = await OpenAsync();
        CommandResult none = await new SendSecretCommand().ExecuteAsync(session, new CommandArgs(), TestContext.Current.CancellationToken);
        Assert.Equal("SENDSECRET: give exactly one of windows=, xor127= or ask=", none.Error);
        CommandResult two = await new SendSecretCommand().ExecuteAsync(session,
            new CommandArgs().Set("xor127", "Dwg=").Set("ask", "x"), TestContext.Current.CancellationToken);
        Assert.False(two.Success);
        CommandResult bad = await Send(session, "xor127", "not base64!");
        Assert.Equal("SENDSECRET: the xor127= password is not base64", bad.Error);
    }

    private sealed class FixedPrompt : ISecretPrompt
    {
        private readonly string? _answer;

        public FixedPrompt(string? answer)
        {
            _answer = answer;
        }

        public string? Asked { get; private set; }

        public Task<string?> AskAsync(string question, CancellationToken cancellationToken)
        {
            Asked = question;
            return Task.FromResult(_answer);
        }
    }
}
