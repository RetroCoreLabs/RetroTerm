//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Session;

/// <summary>
/// Automatic replies (PLAN.md item 23): when a rule fires (AutoReplyWatcher), that the session
/// types the reply, that the connection carries and saves the rules, and the AUTOREPLY command.
/// </summary>
public class AutoReplyTests
{
    private static List<AutoReplyRule> Fire(AutoReplyWatcher watcher, string beforeCursor, string screen = "")
    {
        var fired = new List<AutoReplyRule>();
        watcher.Check(beforeCursor, screen, fired);
        return fired;
    }

    [Fact]
    public void APromptRuleFiresOnceWhileThePromptStaysAndAgainWhenItComesBack()
    {
        var watcher = new AutoReplyWatcher();
        watcher.SetRules(new[] { new AutoReplyRule { Pattern = "Password:", Reply = "x\\r" } });

        Assert.Single(Fire(watcher, "Password: "));
        // Still at the prompt (more data came, nothing changed there): no second answer.
        Assert.Empty(Fire(watcher, "Password: "));
        // The answer echoed / a new line: re-armed, and the next prompt is answered again.
        Assert.Empty(Fire(watcher, ""));
        Assert.Single(Fire(watcher, "Password:"));
    }

    [Fact]
    public void APromptRuleOnlyMatchesRightBeforeTheCursor()
    {
        var watcher = new AutoReplyWatcher();
        watcher.SetRules(new[] { new AutoReplyRule { Pattern = "login:", Reply = "guest\\r" } });

        Assert.Empty(Fire(watcher, "last login: Mon"));
        Assert.Single(Fire(watcher, "host login: "));
    }

    [Fact]
    public void AnAnywhereRuleFiresWhenTheCountGoesUp()
    {
        var watcher = new AutoReplyWatcher();
        watcher.SetRules(new[] { new AutoReplyRule { Pattern = "--More--", Reply = " ", Anywhere = true } });

        Assert.Single(Fire(watcher, "", "a\n--More--"));
        Assert.Empty(Fire(watcher, "", "a\n--More--"));
        Assert.Empty(Fire(watcher, "", "b"));
        Assert.Single(Fire(watcher, "", "--More--\nc"));
        Assert.Single(Fire(watcher, "", "--More--\n--More--"));
    }

    [Fact]
    public void OnceIgnoreCaseAndSwitchedOffRules()
    {
        var watcher = new AutoReplyWatcher();
        watcher.SetRules(new[]
        {
            new AutoReplyRule { Pattern = "LOGIN:", Reply = "a", IgnoreCase = true, OncePerConnection = true },
            new AutoReplyRule { Pattern = "login:", Reply = "b", Enabled = false },
        });

        List<AutoReplyRule> fired = Fire(watcher, "login:");
        Assert.Single(fired);
        Assert.Equal("a", fired[0].Reply);
        Fire(watcher, "");
        Assert.Empty(Fire(watcher, "login:"));

        // A new connection arms it again.
        watcher.ResetForNewConnection();
        Assert.Single(Fire(watcher, "login:"));
    }

    [Fact]
    public async Task TheSessionTypesTheReplyWhenTheHostShowsThePrompt()
    {
        var session = new TerminalSession(new VT100Emulator(80, 24), "Test");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        var fired = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        session.AutoReplyFired += (_, problem) => fired.TrySetResult(problem);
        await session.SetAutoRepliesAsync(new[] { new AutoReplyRule { Pattern = "login:", Reply = "guest\\r" } });

        connection.SimulateReceive(Encoding.ASCII.GetBytes("Welcome\r\nhost login: "));

        // The event is raised after the typing, so the bytes are on the connection when it arrives.
        Assert.Null(await fired.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.Equal("guest\r", connection.GetLastSentAsString());
        session.Dispose();
    }

    [Fact]
    public async Task APromptAlreadyOnTheScreenIsAnsweredWhenTheRulesArrive()
    {
        // The window puts the rules on the tab after the connection opens; a fast host may be at
        // its prompt already, and no more data comes to trigger a check.
        var session = new TerminalSession(new VT100Emulator(80, 24), "Test");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        connection.SimulateReceive(Encoding.ASCII.GetBytes("login: "));
        await session.FlushAsync();

        var fired = new TaskCompletionSource<string?>(TaskCreationOptions.RunContinuationsAsynchronously);
        session.AutoReplyFired += (_, problem) => fired.TrySetResult(problem);
        var parameters = new ConnectionFactory.ConnectionParameters
        {
            AutoReplies = new List<AutoReplyRule> { new AutoReplyRule { Pattern = "login:", Reply = "me\\r" } },
        };
        Ibm3270ConnectionSettings.ApplyToSession(session, parameters);

        Assert.Null(await fired.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken));
        Assert.Equal("me\r", connection.GetLastSentAsString());
        session.Dispose();
    }

    [Fact]
    public void AStoredConnectionKeepsItsRulesThroughJsonAndOntoTheParameters()
    {
        var config = new HostConfiguration { Name = "unix" };
        config.AutoReplies.Add(new AutoReplyRule { Pattern = "login:", Reply = "me\\r", OncePerConnection = true });

        HostConfiguration back = JsonSerializer.Deserialize<HostConfiguration>(JsonSerializer.Serialize(config))!;
        Assert.Single(back.AutoReplies);
        Assert.Equal("me\\r", back.AutoReplies[0].Reply);
        Assert.True(back.AutoReplies[0].OncePerConnection);

        ConnectionFactory.ConnectionParameters parameters = back.ToConnectionParameters();
        Assert.NotNull(parameters.AutoReplies);
        Assert.Equal("login:", parameters.AutoReplies![0].Pattern);
        Assert.Single(back.Clone().AutoReplies);

        // None: the parameters carry nothing, and the session's old rules are cleared.
        Assert.Null(new HostConfiguration().ToConnectionParameters().AutoReplies);
    }

    [Fact]
    public async Task TheAutoReplyCommandAddsListsSwitchesAndRemoves()
    {
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);
        var session = new TerminalSession(new VT100Emulator(80, 24), "Test");

        CommandResult added = await registry.ExecuteAsync("AUTOREPLY", session, new CommandArgs()
            .Set("action", "add").Set("pattern", "Password:").Set("reply", "x\\r").Set("once", "true"),
            TestContext.Current.CancellationToken);
        Assert.True(added.Success, added.Output);
        Assert.Single(session.AutoReplies.GetRules());
        Assert.True(session.AutoReplies.GetRules()[0].OncePerConnection);

        CommandResult off = await registry.ExecuteAsync("AUTOREPLY", session, new CommandArgs().Set("action", "off").Set("number", "1"),
            TestContext.Current.CancellationToken);
        Assert.True(off.Success, off.Output);
        Assert.False(session.AutoReplies.GetRules()[0].Enabled);
        Assert.False(session.AutoReplies.HasEnabledRules);

        CommandResult list = await registry.ExecuteAsync("AUTOREPLY", session, new CommandArgs(), TestContext.Current.CancellationToken);
        Assert.Contains("\"Password:\"", list.Output);

        CommandResult nothing = await registry.ExecuteAsync("AUTOREPLY", session, new CommandArgs().Set("action", "add").Set("pattern", "x"),
            TestContext.Current.CancellationToken);
        Assert.False(nothing.Success);

        CommandResult removed = await registry.ExecuteAsync("AUTOREPLY", session, new CommandArgs().Set("action", "remove").Set("number", "1"),
            TestContext.Current.CancellationToken);
        Assert.True(removed.Success, removed.Output);
        Assert.Empty(session.AutoReplies.GetRules());
        session.Dispose();
    }

    /// <summary>
    /// AUTOREPLY save=true (Ronny, 1 December 2026): the tab's rules after the change are handed to
    /// the host's store for the stored connection the tab came from.
    /// </summary>
    [Fact]
    public async Task SaveTrueStoresTheTabsRulesWithItsStoredConnection()
    {
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);
        List<AutoReplyRule>? saved = null;
        AutoReplyCommand.UseStore(registry, new AutoReplyStore(_ => "unix", (_, rules) =>
        {
            saved = rules;
            return Task.FromResult<string?>(null);
        }));
        var session = new TerminalSession(new VT100Emulator(80, 24), "Test");

        CommandResult added = await registry.ExecuteAsync("AUTOREPLY", session, new CommandArgs()
            .Set("action", "add").Set("pattern", "login:").Set("reply", "me\\r").Set("save", "true"),
            TestContext.Current.CancellationToken);

        Assert.True(added.Success, added.Error);
        Assert.Contains("saved with unix", added.Output, StringComparison.Ordinal);
        Assert.NotNull(saved);
        Assert.Single(saved!);
        Assert.Equal("login:", saved[0].Pattern);
        Assert.Single(session.AutoReplies.GetRules());

        // save=true on its own saves the rules the tab has, unchanged.
        saved = null;
        CommandResult listed = await registry.ExecuteAsync("AUTOREPLY", session, new CommandArgs().Set("save", "true"),
            TestContext.Current.CancellationToken);
        Assert.True(listed.Success, listed.Error);
        Assert.Single(saved!);
        session.Dispose();
    }

    [Fact]
    public async Task SaveTrueOnATabWithNoStoredConnectionIsRefusedAndChangesNothing()
    {
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);
        bool called = false;
        AutoReplyCommand.UseStore(registry, new AutoReplyStore(_ => null, (_, _) =>
        {
            called = true;
            return Task.FromResult<string?>(null);
        }));
        var session = new TerminalSession(new VT100Emulator(80, 24), "Test");

        CommandResult refused = await registry.ExecuteAsync("AUTOREPLY", session, new CommandArgs()
            .Set("action", "add").Set("pattern", "login:").Set("reply", "me").Set("save", "true"),
            TestContext.Current.CancellationToken);

        Assert.False(refused.Success);
        Assert.Contains("not opened from a stored connection", refused.Error, StringComparison.Ordinal);
        Assert.Empty(session.AutoReplies.GetRules());
        Assert.False(called);
        session.Dispose();
    }

    [Fact]
    public async Task SaveTrueWhereTheHostKeepsNoConnectionsIsRefusedByName()
    {
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);
        var session = new TerminalSession(new VT100Emulator(80, 24), "Test");

        CommandResult refused = await registry.ExecuteAsync("AUTOREPLY", session, new CommandArgs()
            .Set("action", "add").Set("pattern", "login:").Set("reply", "me").Set("save", "true"),
            TestContext.Current.CancellationToken);

        Assert.False(refused.Success);
        Assert.Contains("does not keep stored connections", refused.Error, StringComparison.Ordinal);
        Assert.Empty(session.AutoReplies.GetRules());
        session.Dispose();
    }

    [Fact]
    public async Task SendAllTypesIntoEveryConnectedTabAndNamesTheOthers()
    {
        var first = new TerminalSession(new VT100Emulator(80, 24), "one");
        var second = new TerminalSession(new VT100Emulator(80, 24), "two");
        var offline = new TerminalSession(new VT100Emulator(80, 24), "three");
        var a = new InMemoryConnection();
        var b = new InMemoryConnection();
        await first.ConnectAsync(a, TestContext.Current.CancellationToken);
        await second.ConnectAsync(b, TestContext.Current.CancellationToken);

        var registry = new CommandRegistry();
        SendAllCommand.RegisterAll(registry, () => new[] { first, second, offline });
        CommandResult result = await registry.ExecuteAsync("SENDALL", first, new CommandArgs().Set("text", "WHO\r"),
            TestContext.Current.CancellationToken);

        Assert.True(result.Success, result.Output);
        Assert.Equal("WHO\r", a.GetLastSentAsString());
        Assert.Equal("WHO\r", b.GetLastSentAsString());
        Assert.Contains("typed into 2 of 3 tabs", result.Output);
        Assert.Contains("three: not connected", result.Output);
        first.Dispose();
        second.Dispose();
        offline.Dispose();
    }
}
