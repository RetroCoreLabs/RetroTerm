//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Threading.Tasks;
using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Scripting;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Ibm3270;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Commands;

/// <summary>
/// MACRO: what is typed into a 3270 tab, saved as a script that types it again (PLAN.md Q5a,
/// 26 December 2026). On a script library in a folder of the test's own.
/// </summary>
public sealed class MacroCommandTests : IDisposable
{
    // EW, WCC restore; a protected "NAME" field (columns 1-5 counted from 1), an input field from
    // column 6 holding ten spaces, then a field the screen does not show (X'4C': unprotected,
    // non-display, GA23-0059-4 p. 3-5) for a password; the cursor at the start of the input field.
    private static readonly byte[] LogonScreen =
    {
        Command3270.EraseWrite, 0x02,
        Order3270.StartField, 0x60, 0xD5, 0xC1, 0xD4, 0xC5,
        Order3270.StartField, 0x40,
        Order3270.InsertCursor,
        0x40, 0x40, 0x40, 0x40, 0x40, 0x40, 0x40, 0x40, 0x40, 0x40,
        Order3270.StartField, 0x4C,
    };

    private readonly string _folder = Path.Combine(Path.GetTempPath(), "RetroTermMacros-" + Guid.NewGuid().ToString("N"));
    private readonly ScriptLibrary _library;
    private readonly MacroCommand _command;

    public MacroCommandTests()
    {
        _library = new ScriptLibrary(_folder);
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);
        _command = new MacroCommand(registry, _library);
    }

    public void Dispose()
    {
        if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
    }

    private Task<CommandResult> Macro(TerminalSession session, params string[] pairs)
    {
        var args = new CommandArgs();
        for (int i = 0; i + 1 < pairs.Length; i += 2)
        {
            args.Set(pairs[i], pairs[i + 1]);
        }

        return _command.ExecuteAsync(session, args, TestContext.Current.CancellationToken);
    }

    [Fact]
    public async Task WhatIsTypedIsSavedAsTheLinesThatTypeItAgainAndAPasswordIsKeptOnlyAsTheRuleSays()
    {
        var emulator = new Ibm3270Emulator();
        using var session = new TerminalSession(emulator, "Macro");
        var connection = new InMemoryConnection();
        await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
        connection.SimulateReceive(LogonScreen);
        await session.FlushAsync();

        CommandResult start = await Macro(session, "action", "start", "name", "logon");
        Assert.True(start.Success, start.Error);

        // Typed, a click on column 8 of row 1 (counted from 0: row 0, column 7), Tab to the
        // password field, a password, Enter. The keys go through the key map as the window's do.
        Assert.True(emulator.HandleText("ab$\"c"));
        Assert.True(emulator.PointerClick(0, 7, doubleClick: false));
        Assert.True(emulator.HandleKey("Tab", false, false, false));
        Assert.True(emulator.HandleText("pw"));
        Assert.True(emulator.HandleKey("Enter", false, false, false));
        await session.FlushAsync();

        CommandResult status = await Macro(session, "action", "status");
        Assert.EndsWith(MacroCommand.PasswordCharactersMarker + "2", status.Output);

        // Ronny's rule of 27 December 2026: on Windows the password is kept with Windows Data
        // Protection and nothing is asked; anywhere else the stop needs the user's answer first.
        if (!ScriptSecret.HasWindowsProtection)
        {
            CommandResult unanswered = await Macro(session, "action", "stop");
            Assert.False(unanswered.Success);
            Assert.Contains("unsafepassword=allow", unanswered.Error);
            Assert.EndsWith("2", (await Macro(session, "action", "status")).Output);
        }

        CommandResult stop = await Macro(session, "action", "stop", "unsafepassword", "refuse");
        Assert.True(stop.Success, stop.Error);

        string text = File.ReadAllText(_library.PathFor("logon"));
        string[] lines = text.Split('\n');
        Assert.StartsWith("# Macro logon, recorded by RetroTerm ", lines[0]);
        Assert.Equal("SEND \"ab$$\\\"c\"", lines[1]);
        Assert.Equal("CURSOR 1 8", lines[2]);
        Assert.Equal("SENDKEY IBM.TAB", lines[3]);
        if (ScriptSecret.HasWindowsProtection)
        {
            Assert.Contains("the password is kept with Windows Data Protection", stop.Output);
            Assert.StartsWith("SENDSECRET windows=\"", lines[4]);
        }
        else
        {
            Assert.Contains("the password was not kept: the script asks for it when it runs", stop.Output);
            Assert.Equal("SENDSECRET ask=\"Password 1 of this script (2 characters were typed when it was recorded)\"", lines[4]);
        }

        Assert.Equal("SENDKEY IBM.ENTER", lines[5]);
        Assert.Equal("WAITUNLOCK", lines[6]);
        Assert.Equal("", lines[7]);
        Assert.Equal(8, lines.Length);
        Assert.DoesNotContain("pw", text);
    }

    [Fact]
    public async Task OnWindowsTheKeptPasswordIsTypedAgainWhenTheMacroIsPlayed()
    {
        Assert.SkipUnless(ScriptSecret.HasWindowsProtection, "Windows Data Protection is only on Windows");
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);

        var recorded = new Ibm3270Emulator();
        using var first = new TerminalSession(recorded, "Recorded");
        var firstConnection = new InMemoryConnection();
        await first.ConnectAsync(firstConnection, TestContext.Current.CancellationToken);
        firstConnection.SimulateReceive(LogonScreen);
        await first.FlushAsync();

        Assert.True((await Macro(first, "action", "start", "name", "pw")).Success);
        Assert.True(recorded.HandleKey("Tab", false, false, false));
        Assert.True(recorded.HandleText("pw"));
        await first.FlushAsync();
        Assert.True((await Macro(first, "action", "stop")).Success);

        // Enter is pressed by hand after the playback: recorded, it is followed by WAITUNLOCK,
        // and no host answers here to unlock the keyboard.
        var played3270 = new Ibm3270Emulator();
        using var second = new TerminalSession(played3270, "Played");
        var secondConnection = new InMemoryConnection();
        await second.ConnectAsync(secondConnection, TestContext.Current.CancellationToken);
        secondConnection.SimulateReceive(LogonScreen);
        await second.FlushAsync();
        secondConnection.ClearSentData();

        ParsedScript script = new ScriptParser(registry).Parse(_library.Load("pw"));
        Assert.True(script.IsValid);
        ScriptRunResult played = await new ScriptRunner(registry).RunAsync(script, second, TestContext.Current.CancellationToken);
        Assert.True(played.Success, played.Error);
        Assert.True(played3270.HandleKey("Enter", false, false, false));
        await second.FlushAsync();

        // Enter reads the changed fields back to the host: the password field's text, in EBCDIC
        // (p X'97', w X'A6'), is in what was sent.
        Assert.True(SentContains(secondConnection, new byte[] { 0x97, 0xA6 }));
    }

    [Fact]
    public async Task PlayedOnASecondTabTheMacroLeavesTheSameScreen()
    {
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);

        var recorded = new Ibm3270Emulator();
        using var first = new TerminalSession(recorded, "Recorded");
        var firstConnection = new InMemoryConnection();
        await first.ConnectAsync(firstConnection, TestContext.Current.CancellationToken);
        firstConnection.SimulateReceive(LogonScreen);
        await first.FlushAsync();

        Assert.True((await Macro(first, "action", "start", "name", "edit")).Success);
        // Typed, then a click on the b (row 0, column 7 counted from 0) and a Z over it, then Tab.
        Assert.True(recorded.HandleText("ab$\"c"));
        Assert.True(recorded.PointerClick(0, 7, doubleClick: false));
        Assert.True(recorded.HandleText("Z"));
        Assert.True(recorded.HandleKey("Tab", false, false, false));
        await first.FlushAsync();
        CommandResult stop = await Macro(first, "action", "stop");
        Assert.True(stop.Success, stop.Error);

        using var second = new TerminalSession(new Ibm3270Emulator(), "Played");
        var secondConnection = new InMemoryConnection();
        await second.ConnectAsync(secondConnection, TestContext.Current.CancellationToken);
        secondConnection.SimulateReceive(LogonScreen);
        await second.FlushAsync();

        ParsedScript script = new ScriptParser(registry).Parse(_library.Load("edit"));
        Assert.True(script.IsValid);
        ScriptRunResult played = await new ScriptRunner(registry).RunAsync(script, second, TestContext.Current.CancellationToken);
        Assert.True(played.Success, played.Error);
        await second.FlushAsync();

        // The whole screen text, as READSCREEN gives it; line 25, the status line, shows where
        // the cursor is, so the cursor is compared too.
        CommandResult firstScreen = await new ReadScreenCommand().ExecuteAsync(first, new CommandArgs(), TestContext.Current.CancellationToken);
        CommandResult secondScreen = await new ReadScreenCommand().ExecuteAsync(second, new CommandArgs(), TestContext.Current.CancellationToken);
        Assert.Contains("aZ$\"c", firstScreen.Output);
        Assert.Equal(firstScreen.Output, secondScreen.Output);
    }

    [Fact]
    public async Task StartIsRefusedOffA3270OnATakenNameAndTwice()
    {
        using (var vt = new TerminalSession(new VT100Emulator(80, 24), "Vt"))
        {
            CommandResult offA3270 = await Macro(vt, "action", "start", "name", "x");
            Assert.False(offA3270.Success);
            Assert.StartsWith("MACRO start: only an IBM 3270 tab can record a macro", offA3270.Error);
        }

        using var session = new TerminalSession(new Ibm3270Emulator(), "Macro");
        _library.Save("taken", "# old\n");
        CommandResult taken = await Macro(session, "action", "start", "name", "taken");
        Assert.False(taken.Success);
        Assert.Contains("give replace=true to save over it", taken.Error);

        Assert.True((await Macro(session, "action", "start", "name", "taken", "replace", "true")).Success);
        CommandResult twice = await Macro(session, "action", "start", "name", "other");
        Assert.False(twice.Success);
        Assert.Equal("MACRO start: the tab is already recording taken; stop it first", twice.Error);
        Assert.Equal("recording taken, 0 inputs so far", (await Macro(session, "action", "status")).Output);

        Assert.True((await Macro(session, "action", "stop")).Success);
        Assert.Equal("MACRO stop: the tab is not recording", (await Macro(session, "action", "stop")).Error);
    }

    [Fact]
    public void AScriptLiteralReadsBackAsTheTextItWasMadeFrom()
    {
        // Every character the encoder treats specially, and some it leaves alone.
        string text = "a\"b\\c\r\n\t" + (char)27 + (char)1 + (char)127 + "$x ${y} $$ \u00f8 end";
        string literal = ScriptStringEscapes.ToScriptLiteral(text);
        Assert.StartsWith("\"", literal);
        Assert.EndsWith("\"", literal);

        // Back through the parser's own escape table, then the runner's variable expansion, which
        // is what a SEND line goes through when it runs.
        Assert.True(ScriptStringEscapes.TryDecode(literal.Substring(1, literal.Length - 2), out string decoded, out string? error), error);
        Assert.Equal(text, new ScriptContext().Expand(decoded));
    }

    private static bool SentContains(InMemoryConnection connection, byte[] wanted)
    {
        var sent = connection.GetSentData();
        for (int n = 0; n < sent.Count; n++)
        {
            byte[] block = sent[n];
            for (int a = 0; a + wanted.Length <= block.Length; a++)
            {
                int m = 0;
                while (m < wanted.Length && block[a + m] == wanted[m])
                {
                    m++;
                }

                if (m == wanted.Length)
                {
                    return true;
                }
            }
        }

        return false;
    }
}
