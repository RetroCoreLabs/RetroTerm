//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Scripting;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Tests.TDV;
using Xunit;

namespace RetroTerm.Tests.Scripting;

/// <summary>
/// The .rts additions of 1 December 2026 (PLAN.md item 21): WHILE/ENDWHILE, the number
/// comparisons, SET with plus, minus and the string functions, READFIELD, and the on-screen
/// triggers (ON "text" GOSUB label). Each new piece of syntax is also checked to be REFUSED by
/// name when it is written wrong, at parse time.
/// </summary>
public class ScriptLanguageExtensionTests : IDisposable
{
    private readonly VT100Emulator _emulator;
    private readonly TerminalSession _session;
    private readonly InMemoryConnection _connection;
    private readonly CommandRegistry _registry;
    private readonly ScriptParser _parser;
    private readonly ScriptRunner _runner;

    public ScriptLanguageExtensionTests()
    {
        _emulator = new VT100Emulator(80, 24);
        _session = new TerminalSession(_emulator, "LanguageTest");
        _connection = new InMemoryConnection();
        _registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(_registry);
        _parser = new ScriptParser(_registry);
        _runner = new ScriptRunner(_registry);
    }

    public void Dispose()
    {
        _session.Dispose();
    }

    /// <summary>
    /// Everything sent so far, joined.
    /// </summary>
    private string AllSent()
    {
        var sent = _connection.GetSentData();
        var sb = new StringBuilder();
        for (int i = 0; i < sent.Count; i++)
        {
            sb.Append(Encoding.UTF8.GetString(sent[i]));
        }
        return sb.ToString();
    }

    private async Task<ScriptRunResult> RunAsync(string text, ScriptContext? context = null)
    {
        var script = _parser.Parse(text);
        Assert.True(script.IsValid, script.IsValid ? string.Empty : script.Errors[0].ToString());
        return await _runner.RunAsync(script, _session, TestContext.Current.CancellationToken, context: context);
    }

    // ─────────────────────────────────────────────────────────────
    // WHILE
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task While_CountsWithPlus_RunsTheBlockThreeTimes()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);

        var result = await RunAsync(
            "SET n 0\n" +
            "WHILE $n < 3\n" +
            "SEND \"x$n\"\n" +
            "SET n $n + 1\n" +
            "ENDWHILE\n" +
            "SEND \"end\"\n");

        Assert.True(result.Success, result.Error);
        Assert.Equal("x0x1x2end", AllSent());
    }

    [Fact]
    public async Task While_FalseAtTheStart_SkipsTheBlock()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);

        var result = await RunAsync(
            "SET n 5\n" +
            "WHILE $n <= 4\n" +
            "SEND \"never\"\n" +
            "ENDWHILE\n" +
            "SEND \"after\"\n");

        Assert.True(result.Success, result.Error);
        Assert.Equal("after", AllSent());
    }

    [Fact]
    public async Task While_NestsWithIf()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);

        var result = await RunAsync(
            "SET n 3\n" +
            "WHILE $n > 0\n" +
            "IF $n == \"2\"\n" +
            "SEND \"two\"\n" +
            "ELSE\n" +
            "SEND \"$n\"\n" +
            "ENDIF\n" +
            "SET n $n - 1\n" +
            "ENDWHILE\n");

        Assert.True(result.Success, result.Error);
        Assert.Equal("3two1", AllSent());
    }

    [Fact]
    public async Task While_WithoutAnEnd_IsCaughtByTheStepLimit()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);

        var result = await RunAsync(
            "WHILE \"a\" == \"a\"\n" +
            "SET x 1\n" +
            "ENDWHILE\n");

        Assert.False(result.Success);
        Assert.Contains("runaway", result.Error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ENDWHILE\n", "ENDWHILE without a matching WHILE")]
    [InlineData("WHILE $a == \"b\"\nSET x 1\n", "WHILE without a matching ENDWHILE")]
    [InlineData("WHILE $a == \"b\"\nENDIF\n", "use ENDWHILE")]
    [InlineData("IF $a == \"b\"\nENDWHILE\nENDIF\n", "use ENDIF")]
    [InlineData("WHILE $a == \"b\"\nELSE\nENDWHILE\n", "ELSE inside the WHILE")]
    [InlineData("WHILE $a =< 3\nENDWHILE\n", "WHILE operator '=<' is not valid")]
    [InlineData("WHILE $a\nENDWHILE\n", "WHILE needs")]
    [InlineData("WHILE $a == \"b\"\nENDWHILE now\n", "ENDWHILE takes no arguments")]
    public void While_WrittenWrong_IsRefusedByName(string text, string expected)
    {
        var script = _parser.Parse(text);

        Assert.False(script.IsValid);
        Assert.Contains(expected, script.Errors[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task NumberComparison_OnText_FailsTheScriptWithTheReason()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);

        var result = await RunAsync("SET n abc\nIF $n < 3\nSEND \"x\"\nENDIF\n");

        Assert.False(result.Success);
        Assert.Contains("'abc' is not a whole number", result.Error, StringComparison.Ordinal);
        Assert.Equal(2, result.FailedStep!.LineNumber);
        Assert.Empty(_connection.GetSentData());
    }

    // ─────────────────────────────────────────────────────────────
    // SET: plus, minus and the string functions
    // ─────────────────────────────────────────────────────────────

    [Theory]
    [InlineData("+", "7", "5", "12")]
    [InlineData("-", "7", "10", "-3")]
    [InlineData("+", "-2", "2", "0")]
    public void Arithmetic_AddsAndSubtractsWholeNumbers(string op, string a, string b, string expected)
    {
        Assert.True(ScriptFunctions.TryEvaluate(op, new[] { a, b }, out var value, out var error), error);
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("1.5")]
    [InlineData("")]
    [InlineData("12abc")]
    public void Arithmetic_OnSomethingThatIsNotAWholeNumber_Fails(string a)
    {
        Assert.False(ScriptFunctions.TryEvaluate("+", new[] { a, "1" }, out _, out var error));
        Assert.Contains("is not a whole number", error, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("LENGTH", new[] { "HELLO" }, "5")]
    [InlineData("UPPER", new[] { "MixEd" }, "MIXED")]
    [InlineData("LOWER", new[] { "MixEd" }, "mixed")]
    [InlineData("TRIM", new[] { "  a b  " }, "a b")]
    [InlineData("LEFT", new[] { "SINTRAN", "3" }, "SIN")]
    [InlineData("LEFT", new[] { "AB", "9" }, "AB")]
    [InlineData("SUBSTR", new[] { "SINTRAN", "4", "3" }, "TRA")]
    [InlineData("SUBSTR", new[] { "SINTRAN", "6", "9" }, "AN")]
    [InlineData("SUBSTR", new[] { "AB", "5", "1" }, "")]
    [InlineData("POS", new[] { "TSO READY", "READY" }, "5")]
    [InlineData("POS", new[] { "TSO", "X" }, "0")]
    [InlineData("WORD", new[] { "  JOB00042  ENDED  ", "2" }, "ENDED")]
    [InlineData("WORD", new[] { "ONE", "3" }, "")]
    [InlineData("REPLACE", new[] { "A.B.C", ".", "-" }, "A-B-C")]
    public void Functions_ComputeTheDocumentedValue(string name, string[] operands, string expected)
    {
        Assert.True(ScriptFunctions.TryEvaluate(name, operands, out var value, out var error), error);
        Assert.Equal(expected, value);
    }

    [Theory]
    [InlineData("SUBSTR", new[] { "ABC", "0", "1" }, "start is 0, it must be 1 or more")]
    [InlineData("LEFT", new[] { "ABC", "x" }, "n 'x' is not a whole number")]
    [InlineData("WORD", new[] { "ABC", "0" }, "n is 0, it must be 1 or more")]
    [InlineData("POS", new[] { "ABC", "" }, "the second value is empty")]
    public void Functions_GivenABadPosition_FailWithTheReason(string name, string[] operands, string expected)
    {
        Assert.False(ScriptFunctions.TryEvaluate(name, operands, out _, out var error));
        Assert.Contains(expected, error, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Set_WithFunctionsInAScript_StoresTheResults()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);
        var context = new ScriptContext();

        var result = await RunAsync(
            "SET line \"  job00042 ended  \"\n" +
            "SET t TRIM $line\n" +
            "SET w WORD $t 1\n" +
            "SET u UPPER $w\n" +
            "SET n LENGTH $u\n" +
            "SET n $n - 1\n" +
            "SET literal UPPER\n", context);

        Assert.True(result.Success, result.Error);
        Assert.Equal("JOB00042", context.Get("u"));
        Assert.Equal("7", context.Get("n"));
        Assert.Equal("UPPER", context.Get("literal")); // two values: a plain SET, never a call
    }

    [Theory]
    [InlineData("SET x FOO $a $b\n", "'FOO' is not a function - the functions are LENGTH")]
    [InlineData("SET x SUBSTR $a 1\n", "SET with SUBSTR needs 3 value(s), got 2")]
    [InlineData("SET x UPPER $a $b\n", "SET with UPPER needs 1 value(s), got 2")]
    [InlineData("SET x $a * 2\n", "'*' is not + or -")]
    public void Set_WrittenWrong_IsRefusedByName(string text, string expected)
    {
        var script = _parser.Parse(text);

        Assert.False(script.IsValid);
        Assert.Contains(expected, script.Errors[0].Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Set_PlusOnText_FailsTheScriptAtThatLine()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);

        var result = await RunAsync("SET a x\nSET b $a + 1\nSEND \"never\"\n");

        Assert.False(result.Success);
        Assert.Equal(2, result.FailedStep!.LineNumber);
        Assert.Contains("'x' is not a whole number", result.Error, StringComparison.Ordinal);
        Assert.Empty(_connection.GetSentData());
    }

    // ─────────────────────────────────────────────────────────────
    // READFIELD
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public async Task ReadField_IntoAVariable_ReadsThatPlaceOnTheScreen()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);
        _connection.SimulateReceive(Encoding.ASCII.GetBytes("FIRST LINE\r\nJOB   JOB00042 ENDED"));
        await _session.FlushAsync();
        var context = new ScriptContext();

        var result = await RunAsync(
            "READFIELD 2 7 9 into=job\n" +
            "READFIELD 2 7 9 trim=false into=raw\n" +
            "SEND \"$job\"\n", context);

        Assert.True(result.Success, result.Error);
        Assert.Equal("JOB00042", context.Get("job"));
        Assert.Equal("JOB00042 ", context.Get("raw"));
        Assert.Equal("JOB00042", AllSent());
    }

    [Fact]
    public async Task ReadField_PastTheScreen_IsRefusedWithTheScreenSize()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);

        var outside = await _registry.ExecuteAsync("READFIELD", _session,
            ArgsOf("row", "25", "column", "1", "length", "1"), TestContext.Current.CancellationToken);
        var tooLong = await _registry.ExecuteAsync("READFIELD", _session,
            ArgsOf("row", "1", "column", "75", "length", "10"), TestContext.Current.CancellationToken);

        Assert.False(outside.Success);
        Assert.Contains("rows 1 to 24", outside.Error, StringComparison.Ordinal);
        Assert.False(tooLong.Success);
        Assert.Contains("runs past the end of the row (80 columns)", tooLong.Error, StringComparison.Ordinal);
    }

    [Fact]
    public void ReadField_MissingALength_IsRefusedAtParseTime()
    {
        var script = _parser.Parse("READFIELD 2 7\n");

        Assert.False(script.IsValid);
        Assert.Contains("missing required parameter 'length'", script.Errors[0].Message, StringComparison.Ordinal);
    }

    private static CommandArgs ArgsOf(params string[] pairs)
    {
        var args = new CommandArgs();
        for (int i = 0; i + 1 < pairs.Length; i += 2)
        {
            args.Set(pairs[i], pairs[i + 1]);
        }
        return args;
    }

    // ─────────────────────────────────────────────────────────────
    // On-screen triggers
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// Waits until at least <paramref name="count"/> sends have reached the connection, with a deadline.
    /// </summary>
    private async Task WaitForSendsAsync(int count)
    {
        var clock = Stopwatch.StartNew();
        while (_connection.GetSentData().Count < count)
        {
            Assert.True(clock.ElapsedMilliseconds < 10_000, $"only {_connection.GetSentData().Count} of {count} sends arrived");
            await Task.Delay(10, TestContext.Current.CancellationToken);
        }
    }

    [Fact]
    public async Task Trigger_TextAppearingDuringAWait_RunsTheSubroutineOnceAndTheWaitStillFinishes()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);
        var script = _parser.Parse(
            "ON \"MORE...\" GOSUB more\n" +
            "SEND \"go\"\n" +
            "WAITFOR \"DONE\" where=screen timeout=10000\n" +
            "SEND \"end\"\n" +
            "GOTO finish\n" +
            "LABEL more\n" +
            "SEND \"ack\"\n" +
            "RETURN\n" +
            "LABEL finish\n");
        Assert.True(script.IsValid, script.IsValid ? string.Empty : script.Errors[0].ToString());

        var run = _runner.RunAsync(script, _session, TestContext.Current.CancellationToken);
        await WaitForSendsAsync(1); // "go" is out: the script is at, or in, the WAITFOR
        _connection.SimulateReceive(Encoding.ASCII.GetBytes("MORE..."));
        await WaitForSendsAsync(2); // the trigger's subroutine answered
        _connection.SimulateReceive(Encoding.ASCII.GetBytes("\r\nDONE"));
        var result = await run;

        Assert.True(result.Success, result.Error);
        // "MORE..." stayed on the screen the whole time, and the trigger fired only once.
        Assert.Equal("goackend", AllSent());
        bool noted = false;
        for (int i = 0; i < result.Transcript.Count; i++)
        {
            if (result.Transcript[i].Step.Kind == ScriptStepKind.On)
            {
                noted = true;
                Assert.Contains("GOSUB more", result.Transcript[i].Result.Output, StringComparison.Ordinal);
            }
        }
        Assert.True(noted, "the transcript says nothing about the trigger");
    }

    [Fact]
    public async Task Trigger_TextAlreadyOnTheScreen_FiresBeforeTheNextCommand()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);
        _connection.SimulateReceive(Encoding.ASCII.GetBytes("PRESS ENTER"));
        await _session.FlushAsync();

        var result = await RunAsync(
            "ON \"PRESS ENTER\" GOSUB dismiss\n" +
            "SEND \"a\"\n" +
            "SEND \"b\"\n" +
            "GOTO finish\n" +
            "LABEL dismiss\n" +
            "SEND \"enter\"\n" +
            "RETURN\n" +
            "LABEL finish\n");

        Assert.True(result.Success, result.Error);
        Assert.Equal("enterab", AllSent());
    }

    [Fact]
    public async Task Trigger_Off_StopsIt()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);
        _connection.SimulateReceive(Encoding.ASCII.GetBytes("PRESS ENTER"));
        await _session.FlushAsync();

        var result = await RunAsync(
            "ON \"PRESS ENTER\" GOSUB dismiss\n" +
            "ON \"PRESS ENTER\" OFF\n" +
            "SEND \"a\"\n" +
            "GOTO finish\n" +
            "LABEL dismiss\n" +
            "SEND \"enter\"\n" +
            "RETURN\n" +
            "LABEL finish\n");

        Assert.True(result.Success, result.Error);
        Assert.Equal("a", AllSent());
    }

    /// <summary>
    /// A wait that only waits, for the deadline test: records the wait time it was given each time
    /// it starts, says when it has started, and on its first start waits until it is stopped.
    /// </summary>
    private sealed class ProbeWaitCommand : ISessionCommand
    {
        public readonly List<int> TimeoutsGiven = new List<int>();
        public readonly TaskCompletionSource Started = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

        public string Name => "PROBEWAIT";
        public string Summary => "Test wait";
        public string Example => "PROBEWAIT timeout=5000";
        public bool RestartableWait => true;
        public string WaitTimeParameter => "timeout";

        public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
        {
            new CommandParameter("timeout", CommandParameterType.Int, required: false, defaultValue: "5000", "milliseconds"),
        };

        public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args, CancellationToken cancellationToken)
        {
            lock (TimeoutsGiven)
            {
                TimeoutsGiven.Add(args.GetInt("timeout", -1));
            }

            if (TimeoutsGiven.Count > 1) return CommandResult.Ok();
            Started.TrySetResult();
            await Task.Delay(Timeout.Infinite, cancellationToken);
            return CommandResult.Ok();
        }
    }

    /// <summary>
    /// A wait stopped by a trigger keeps its ORIGINAL deadline when it starts again (Ronny,
    /// 1 December 2026): the time already waited and the subroutine's 300 ms both count, so the
    /// restart is given at most 5000 - 300 ms, never the full 5000 again.
    /// </summary>
    [Fact]
    public async Task Trigger_StoppedWait_RestartsWithWhatIsLeftOfItsDeadline()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);
        var registry = new CommandRegistry();
        BuiltinCommands.RegisterAll(registry);
        var probe = new ProbeWaitCommand();
        registry.Register(probe);
        var script = new ScriptParser(registry).Parse(
            "ON \"MORE\" GOSUB more\n" +
            "PROBEWAIT timeout=5000\n" +
            "GOTO finish\n" +
            "LABEL more\n" +
            "SLEEP 300\n" +
            "RETURN\n" +
            "LABEL finish\n");
        Assert.True(script.IsValid, script.IsValid ? string.Empty : script.Errors[0].ToString());

        var run = new ScriptRunner(registry).RunAsync(script, _session, TestContext.Current.CancellationToken);
        await probe.Started.Task.WaitAsync(TimeSpan.FromSeconds(10), TestContext.Current.CancellationToken);
        _connection.SimulateReceive(Encoding.ASCII.GetBytes("MORE"));
        var result = await run;

        Assert.True(result.Success, result.Error);
        Assert.Equal(2, probe.TimeoutsGiven.Count);
        Assert.Equal(5000, probe.TimeoutsGiven[0]);
        Assert.True(probe.TimeoutsGiven[1] <= 4700, "the restarted wait was given " + probe.TimeoutsGiven[1] + " ms, more than is left of its 5000");
        Assert.True(probe.TimeoutsGiven[1] >= 0, "the restarted wait was given " + probe.TimeoutsGiven[1] + " ms");
    }

    /// <summary>
    /// Every wait a trigger may restart names the parameter that holds its wait time, and it is one
    /// of its own parameters, so a restart can give it only what is left.
    /// </summary>
    [Fact]
    public void RestartableWaits_EachNameTheirWaitTimeParameter()
    {
        var commands = _registry.Commands;
        for (int i = 0; i < commands.Count; i++)
        {
            if (!commands[i].RestartableWait) continue;
            string? name = commands[i].WaitTimeParameter;
            Assert.False(name == null, commands[i].Name + " declares no wait time parameter");
            bool found = false;
            var parameters = commands[i].Parameters;
            for (int k = 0; k < parameters.Count; k++)
            {
                if (string.Equals(parameters[k].Name, name, StringComparison.Ordinal)) found = true;
            }

            Assert.True(found, commands[i].Name + " names " + name + ", which is not one of its parameters");
        }
    }

    [Fact]
    public async Task Trigger_WithRegex_FiresOnAMatchingScreen()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);
        _connection.SimulateReceive(Encoding.ASCII.GetBytes("PRESS RETURN TO GO ON"));
        await _session.FlushAsync();

        var result = await RunAsync(
            "ON \"PRESS (ENTER|RETURN)\" GOSUB dismiss regex=true\n" +
            "SEND \"a\"\n" +
            "GOTO finish\n" +
            "LABEL dismiss\n" +
            "SEND \"enter\"\n" +
            "RETURN\n" +
            "LABEL finish\n");

        Assert.True(result.Success, result.Error);
        Assert.Equal("entera", AllSent());
    }

    [Fact]
    public async Task Trigger_WithoutRegex_TakesTheTextAsWritten()
    {
        await _session.ConnectAsync(_connection, TestContext.Current.CancellationToken);
        _connection.SimulateReceive(Encoding.ASCII.GetBytes("PRESS RETURN TO GO ON"));
        await _session.FlushAsync();

        var result = await RunAsync(
            "ON \"PRESS (ENTER|RETURN)\" GOSUB dismiss\n" +
            "SEND \"a\"\n" +
            "GOTO finish\n" +
            "LABEL dismiss\n" +
            "SEND \"enter\"\n" +
            "RETURN\n" +
            "LABEL finish\n");

        Assert.True(result.Success, result.Error);
        Assert.Equal("a", AllSent());
    }

    [Theory]
    [InlineData("ON \"(\" GOSUB x regex=true\nLABEL x\n", "is not a valid regular expression")]
    [InlineData("ON \"X\" GOSUB x regex=maybe\nLABEL x\n", "regex='maybe' is not true or false")]
    [InlineData("ON \"X\" GOSUB x where=screen\nLABEL x\n", "'where=' is not an option of ON")]
    public void Trigger_WithBadOptions_IsRefusedByName(string text, string expected)
    {
        var script = _parser.Parse(text);

        Assert.False(script.IsValid);
        Assert.Contains(expected, script.Errors[0].Message, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("ON \"X\" GOSUB nowhere\n", "ON ... GOSUB to unknown label 'nowhere'")]
    [InlineData("ON \"X\" GOTO there\nLABEL there\n", "ON needs")]
    [InlineData("ON \"X\"\n", "ON needs")]
    [InlineData("ON \"\" OFF\n", "ON needs")]
    public void Trigger_WrittenWrong_IsRefusedByName(string text, string expected)
    {
        var script = _parser.Parse(text);

        Assert.False(script.IsValid);
        Assert.Contains(expected, script.Errors[0].Message, StringComparison.Ordinal);
    }

    /// <summary>
    /// The commands a trigger may stop half way are declared on the command metadata. Only pure
    /// waits may be on the list: stopping and restarting SEND, HOSTSEND or SUBMIT would do their
    /// work twice.
    /// </summary>
    [Fact]
    public void RestartableWaits_AreExactlyThePureWaits()
    {
        var names = new StringBuilder();
        var commands = _registry.Commands;
        for (int i = 0; i < commands.Count; i++)
        {
            if (commands[i].RestartableWait)
            {
                Assert.False(commands[i].TypesIntoTheTab, commands[i].Name + " types into the tab and cannot be restarted");
                names.Append(commands[i].Name).Append(' ');
            }
        }

        Assert.Equal("WAITFOR WAITIDLE WAITSCREEN SLEEP WAITUNLOCK ", names.ToString());
    }

    [Fact]
    public void LanguageHelp_HasAnEntryForEveryLanguageVerb()
    {
        for (int i = 0; i < ScriptParser.LanguageVerbs.Length; i++)
        {
            Assert.NotNull(ScriptLanguageHelp.Find(ScriptParser.LanguageVerbs[i]));
        }
    }
}
