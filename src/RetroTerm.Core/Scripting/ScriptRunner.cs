//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Session;

namespace RetroTerm.Core.Scripting;

/// <summary>
/// Outcome of one executed script step, for the transcript.
/// </summary>
public sealed class ScriptStepResult
{
    public ScriptStep Step { get; }
    public CommandResult Result { get; }

    /// <summary>
    /// True when this step's command exists to produce output (READSCREEN, READNEW,
    /// STATUS, HELP — ISessionCommand.ProducesOutput): transcript renderers print
    /// the output of these steps even on success.
    /// </summary>
    public bool ShowOutput { get; }

    public ScriptStepResult(ScriptStep step, CommandResult result, bool showOutput = false)
    {
        Step = step;
        Result = result;
        ShowOutput = showOutput;
    }
}

/// <summary>
/// Outcome of a script run: per-step transcript with timings, and — when it stopped
/// early — which step failed and why. The session is ALWAYS left live: when a step
/// misbehaves, the caller pokes at the same session one command at a time
/// ("a script that stops on the failing step and hands the live session back is the
/// ideal" - the rule came from the 4 August 2026 handover for the MCP terminal control,
/// now retired).
/// </summary>
public sealed class ScriptRunResult
{
    /// <summary>
    /// True when every non-optional step succeeded.
    /// </summary>
    public bool Success { get; }

    /// <summary>
    /// Everything that ran, in order, with per-step output and timing.
    /// </summary>
    public IReadOnlyList<ScriptStepResult> Transcript { get; }

    /// <summary>
    /// The step that stopped the script, or null on success.
    /// </summary>
    public ScriptStep? FailedStep { get; }

    /// <summary>
    /// Why the run stopped early, or null on success.
    /// </summary>
    public string? Error { get; }

    /// <summary>
    /// True when the run stopped because the connection dropped (rule 6: say so).
    /// </summary>
    public bool ConnectionLost { get; }

    /// <summary>
    /// Total run time.
    /// </summary>
    public TimeSpan Elapsed { get; }

    public ScriptRunResult(bool success, IReadOnlyList<ScriptStepResult> transcript,
        ScriptStep? failedStep, string? error, bool connectionLost, TimeSpan elapsed)
    {
        Success = success;
        Transcript = transcript;
        FailedStep = failedStep;
        Error = error;
        ConnectionLost = connectionLost;
        Elapsed = elapsed;
    }
}

/// <summary>
/// Executes a parsed script against a session, one step at a time, through the
/// command registry — the same dispatch path MCP tools use.
///
/// Behavior contract (from the handover's hard-won rules):
///  - Steps sequence via WAITFOR, never guessed delays — that is the DSL's job.
///  - STOPS at the first failing non-optional step and returns; the session stays
///    live and untouched for interactive poking.
///  - A dropped connection aborts the run immediately and the result says which
///    step it happened at, with the transcript so far.
///  - Every step's elapsed time is in the transcript.
/// </summary>
public sealed class ScriptRunner
{
    private readonly CommandRegistry _registry;

    public ScriptRunner(CommandRegistry registry)
    {
        _registry = registry ?? throw new ArgumentNullException(nameof(registry));
    }

    /// <summary>
    /// Runs the script. Throws ArgumentException for a script with parse errors —
    /// validation belongs to the editor/caller, running a broken script is a bug.
    /// Progress (when given) receives each step result as it completes.
    /// </summary>
    public async Task<ScriptRunResult> RunAsync(ParsedScript script, TerminalSession session,
        CancellationToken cancellationToken = default, IProgress<ScriptStepResult>? progress = null,
        ScriptContext? context = null)
    {
        if (script == null) throw new ArgumentNullException(nameof(script));
        if (session == null) throw new ArgumentNullException(nameof(session));

        // The variable store. Callers can pass one in (the console shares its context
        // across commands and RUNs); scripts started fresh get an empty one.
        context ??= new ScriptContext();
        if (!script.IsValid)
        {
            throw new ArgumentException(
                $"Script has {script.Errors.Count} parse error(s) — first: {script.Errors[0]}", nameof(script));
        }

        var transcript = new List<ScriptStepResult>(script.Steps.Count);
        var stopwatch = Stopwatch.StartNew();

        // A dropped connection must abort the run even mid-step: the flag fails the
        // step evaluation below, and the linked token cancels a step blocked in a
        // long WAITFOR so the abort is prompt (rule 6: say so, don't hang).
        bool connectionLost = false;
        using var lostCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        void OnLost(string reason)
        {
            Volatile.Write(ref connectionLost, true);
            try { lostCts.Cancel(); } catch (ObjectDisposedException) { /* run already over */ }
        }

        session.ConnectionLost += OnLost;
        try
        {
            var steps = script.Steps;

            // Program counter + GOSUB return stack. Control flow (LABEL/GOTO/GOSUB/
            // RETURN and ontimeout jumps) is interpreted here; the parser already
            // validated that every target label exists.
            int pc = 0;
            var returnStack = new Stack<int>();
            int executed = 0;

            // On-screen triggers (ON "text" GOSUB label). triggerDepth is the GOSUB depth a
            // trigger's subroutine runs at, or -1 when none is running: while one runs, no
            // trigger fires, so a handler cannot set itself off again and again.
            var triggers = new List<Trigger>();
            int triggerDepth = -1;

            // A wait a trigger stopped: which step, at which GOSUB depth, and the moment its FIRST
            // start runs out (Stopwatch ticks). When the wait starts again after the subroutine it
            // is given only the time left, so a trigger can never make a wait longer than written
            // (Ronny, 1 December 2026). -1 when no wait is waiting to restart.
            int restartPc = -1;
            int restartDepth = -1;
            long restartDeadline = 0;

            while (pc < steps.Count)
            {
                cancellationToken.ThrowIfCancellationRequested();

                // Backstop against a tight GOTO loop with no waits: a legitimate retry
                // loop always contains a WAITFOR/WAITIDLE/SLEEP, so real scripts never
                // get anywhere near this.
                executed++;
                if (executed > MaxExecutedSteps)
                {
                    return new ScriptRunResult(false, transcript, steps[pc],
                        $"Script aborted after executing {MaxExecutedSteps} steps — runaway GOTO loop?",
                        connectionLost: false, stopwatch.Elapsed);
                }

                var step = steps[pc];

                // Control-flow steps never touch the session.
                switch (step.Kind)
                {
                    case ScriptStepKind.Label:
                        pc++;
                        continue;

                    case ScriptStepKind.Goto:
                        pc = script.Labels[step.TargetLabel!];
                        continue;

                    case ScriptStepKind.Gosub:
                        returnStack.Push(pc + 1);
                        pc = script.Labels[step.TargetLabel!];
                        continue;

                    case ScriptStepKind.Return:
                        if (returnStack.Count == 0)
                        {
                            return new ScriptRunResult(false, transcript, step,
                                $"RETURN at line {step.LineNumber} without a matching GOSUB",
                                connectionLost: false, stopwatch.Elapsed);
                        }
                        pc = returnStack.Pop();
                        // Leaving a trigger's subroutine: triggers are looked for again.
                        if (triggerDepth >= 0 && returnStack.Count < triggerDepth)
                        {
                            triggerDepth = -1;
                        }
                        continue;

                    case ScriptStepKind.Set:
                    {
                        // Both name and value may reference other variables.
                        string value;
                        if (step.SetFunction == null)
                        {
                            value = context.Expand(step.SetValue!);
                        }
                        else
                        {
                            var operands = new string[step.SetOperands!.Count];
                            for (int k = 0; k < operands.Length; k++)
                            {
                                operands[k] = context.Expand(step.SetOperands[k]);
                            }
                            if (!ScriptFunctions.TryEvaluate(step.SetFunction, operands, out value, out var setError))
                            {
                                return new ScriptRunResult(false, transcript, step,
                                    $"Step at line {step.LineNumber} failed: {setError}",
                                    connectionLost: false, stopwatch.Elapsed);
                            }
                        }
                        context.Set(context.Expand(step.SetName!), value);
                        pc++;
                        continue;
                    }

                    case ScriptStepKind.If:
                    case ScriptStepKind.While:
                    {
                        // Condition false → jump PAST the matching ELSE/ENDIF/ENDWHILE marker.
                        if (!TryEvaluateCondition(context, step, out bool holds, out var conditionError))
                        {
                            return new ScriptRunResult(false, transcript, step,
                                $"Step at line {step.LineNumber} failed: {conditionError}",
                                connectionLost: false, stopwatch.Elapsed);
                        }
                        pc = holds ? pc + 1 : step.JumpIndex + 1;
                        continue;
                    }

                    case ScriptStepKind.EndWhile:
                        // Back to the WHILE, which tests its condition again.
                        pc = step.JumpIndex;
                        continue;

                    case ScriptStepKind.On:
                    {
                        string text = context.Expand(step.SetValue!);
                        int existing = FindTrigger(triggers, text);
                        Regex? pattern = null;
                        if (!step.TriggerOff && step.TriggerRegex && text.Length > 0)
                        {
                            // Checked again here: a pattern built from a variable is only known now.
                            if (!TryMakeTriggerRegex(text, out pattern, out string? regexError))
                            {
                                return new ScriptRunResult(false, transcript, step,
                                    $"Step at line {step.LineNumber} failed: {regexError}",
                                    connectionLost: false, stopwatch.Elapsed);
                            }
                        }
                        if (step.TriggerOff)
                        {
                            if (existing >= 0)
                            {
                                triggers.RemoveAt(existing);
                            }
                        }
                        else if (text.Length == 0)
                        {
                            // A variable that expanded to nothing would fire on every screen.
                            return new ScriptRunResult(false, transcript, step,
                                $"Step at line {step.LineNumber} failed: the trigger text is empty",
                                connectionLost: false, stopwatch.Elapsed);
                        }
                        else if (existing >= 0)
                        {
                            triggers[existing] = new Trigger(text, pattern, step.TargetLabel!, pc);
                        }
                        else
                        {
                            triggers.Add(new Trigger(text, pattern, step.TargetLabel!, pc));
                        }
                        pc++;
                        continue;
                    }

                    case ScriptStepKind.Else:
                        // Reached from the true branch: skip over the else block.
                        pc = step.JumpIndex + 1;
                        continue;

                    case ScriptStepKind.EndIf:
                        pc++;
                        continue;
                }

                if (Volatile.Read(ref connectionLost))
                {
                    return new ScriptRunResult(false, transcript, step,
                        $"Connection lost before step at line {step.LineNumber}: {step.SourceText}",
                        connectionLost: true, stopwatch.Elapsed);
                }

                // On-screen triggers are looked for before every command. A trigger that fires
                // runs its subroutine first; its RETURN comes back to this same step.
                bool watchTriggers = triggerDepth < 0 && triggers.Count > 0;
                if (watchTriggers)
                {
                    int fired = await FindFiredTriggerAsync(session, triggers).ConfigureAwait(false);
                    if (fired >= 0)
                    {
                        pc = FireTrigger(script, triggers[fired], pc, returnStack, transcript, progress);
                        triggerDepth = returnStack.Count;
                        continue;
                    }
                }

                CommandResult result;
                try
                {
                    // Variable expansion happens at EXECUTION time so values captured
                    // earlier in the run are visible: SEND "LOGIN $user".
                    var expandedArgs = step.Args.ExpandWith(context.Expand);
                    _registry.TryGet(step.CommandName, out var waitCommand);
                    bool restartable = waitCommand != null && waitCommand.RestartableWait;

                    // The first start of a wait (not a restart): remember when it began, so a
                    // restart can be given what is left of ITS deadline.
                    // Commands in the trigger's subroutine (a SLEEP, a SEND) run in between and must
                    // not forget the stopped wait, so only the wait's own step clears it.
                    bool isRestart = restartable && restartPc == pc && restartDepth == returnStack.Count;
                    if (isRestart)
                    {
                        restartPc = -1;
                    }
                    long firstStart = isRestart ? 0 : Stopwatch.GetTimestamp();
                    if (isRestart)
                    {
                        expandedArgs = WithTimeLeft(waitCommand!, expandedArgs, restartDeadline);
                    }

                    if (watchTriggers && restartable)
                    {
                        // A wait is watched for triggers while it waits (ISessionCommand.RestartableWait).
                        var (waited, firedDuringWait) = await ExecuteWatchingTriggersAsync(
                            step.CommandName, session, expandedArgs, triggers, lostCts.Token).ConfigureAwait(false);
                        if (firedDuringWait >= 0)
                        {
                            // The wait was stopped; after the subroutine it starts again with what
                            // is left of the deadline its FIRST start had.
                            if (!isRestart && TryGetWaitTime(waitCommand!, expandedArgs, out long waitMs))
                            {
                                restartPc = pc;
                                restartDepth = returnStack.Count;
                                restartDeadline = firstStart + (waitMs * Stopwatch.Frequency / 1000);
                            }

                            pc = FireTrigger(script, triggers[firedDuringWait], pc, returnStack, transcript, progress);
                            triggerDepth = returnStack.Count;
                            continue;
                        }
                        result = waited!;
                    }
                    else
                    {
                        result = await _registry.ExecuteAsync(step.CommandName, session, expandedArgs, lostCts.Token)
                            .ConfigureAwait(false);
                    }
                }
                catch (OperationCanceledException) when (Volatile.Read(ref connectionLost))
                {
                    // The step was interrupted by the drop, not by the caller.
                    return new ScriptRunResult(false, transcript, step,
                        $"Connection lost during step at line {step.LineNumber}: {step.SourceText}",
                        connectionLost: true, stopwatch.Elapsed);
                }

                bool showOutput = _registry.TryGet(step.CommandName, out var command) && command.ProducesOutput;
                var stepResult = new ScriptStepResult(step, result, showOutput);
                transcript.Add(stepResult);
                progress?.Report(stepResult);

                // into=var: store the step's capture — WAITFOR's matched text (regex
                // group 1 when present), otherwise the command output.
                if (result.Success && step.IntoVariable != null)
                {
                    context.Set(step.IntoVariable, result.CaptureValue ?? result.Output ?? string.Empty);
                }

                if (!result.Success)
                {
                    // A timeout with an ontimeout target is a PLANNED branch (retry
                    // loops), not a failure — jump and keep going.
                    if (result.TimedOut && step.OnTimeoutLabel != null)
                    {
                        pc = script.Labels[step.OnTimeoutLabel];
                        continue;
                    }

                    if (!step.Optional)
                    {
                        // Two ways to learn about a drop: the session's ConnectionLost
                        // event (our flag) OR the command's own detection (WAITFOR sees
                        // the status change directly). The command can finish BEFORE the
                        // event handler runs — check both or the run mislabels the drop
                        // as a generic step failure.
                        if (Volatile.Read(ref connectionLost) || result.ConnectionLost)
                        {
                            return new ScriptRunResult(false, transcript, step,
                                $"Connection lost during step at line {step.LineNumber}: {step.SourceText}",
                                connectionLost: true, stopwatch.Elapsed);
                        }
                        // Stop here, hand the live session back. The transcript has the
                        // partial output; the failing step and its screen are in Result.
                        return new ScriptRunResult(false, transcript, step,
                            $"Step at line {step.LineNumber} failed: {result.Error}",
                            connectionLost: false, stopwatch.Elapsed);
                    }
                }

                pc++;
            }

            return new ScriptRunResult(true, transcript, null, null, false, stopwatch.Elapsed);
        }
        finally
        {
            session.ConnectionLost -= OnLost;
        }
    }

    /// <summary>
    /// Hard ceiling on executed steps per run — a backstop against `LABEL a` /
    /// `GOTO a` spinning forever, far above anything a real script does.
    /// </summary>
    private const int MaxExecutedSteps = 100_000;

    /// <summary>
    /// How often a wait is interrupted to look at the screen for a trigger's text, in milliseconds.
    /// </summary>
    private const int TriggerPollMs = 100;

    /// <summary>
    /// Builds a trigger's regular expression (ON ... regex=true), or says why it cannot be. Built
    /// the way WAITFOR regex=true builds its own (TerminalSessionWait), so the two read a pattern alike.
    /// </summary>
    /// <param name="text">
    /// The pattern.
    /// </param>
    /// <param name="regex">
    /// The expression, or null.
    /// </param>
    /// <param name="error">
    /// Why not, or null.
    /// </param>
    /// <returns>
    /// True when it is a valid .NET regular expression.
    /// </returns>
    internal static bool TryMakeTriggerRegex(string text, out Regex? regex, out string? error)
    {
        try
        {
            regex = new Regex(text);
            error = null;
            return true;
        }
        catch (ArgumentException ex)
        {
            regex = null;
            error = $"ON: \"{text}\" is not a valid regular expression: {ex.Message}";
            return false;
        }
    }

    /// <summary>
    /// How long a wait command was told it may wait, from the parameter it declares
    /// (<see cref="ISessionCommand.WaitTimeParameter"/>) or that parameter's default.
    /// </summary>
    /// <param name="command">
    /// The wait command.
    /// </param>
    /// <param name="args">
    /// The step's arguments, expanded.
    /// </param>
    /// <param name="ms">
    /// The time in milliseconds.
    /// </param>
    /// <returns>
    /// False when the command declares no such parameter or the value is not a whole number; the
    /// wait then starts again as written.
    /// </returns>
    private static bool TryGetWaitTime(ISessionCommand command, CommandArgs args, out long ms)
    {
        ms = 0;
        string? name = command.WaitTimeParameter;
        if (name == null) return false;
        if (!args.TryGet(name, out string value))
        {
            value = string.Empty;
            var parameters = command.Parameters;
            for (int i = 0; i < parameters.Count; i++)
            {
                if (string.Equals(parameters[i].Name, name, StringComparison.OrdinalIgnoreCase))
                {
                    value = parameters[i].DefaultValue ?? string.Empty;
                }
            }
        }

        return long.TryParse(value, System.Globalization.NumberStyles.Integer, System.Globalization.CultureInfo.InvariantCulture, out ms);
    }

    /// <summary>
    /// The arguments with the wait time set to what is left before the deadline; none left is 0,
    /// which makes a wait look once and time out, and a SLEEP return at once.
    /// </summary>
    private static CommandArgs WithTimeLeft(ISessionCommand command, CommandArgs args, long deadline)
    {
        long left = (deadline - Stopwatch.GetTimestamp()) * 1000 / Stopwatch.Frequency;
        if (left < 0) left = 0;
        if (left > int.MaxValue) left = int.MaxValue;
        return args.Set(command.WaitTimeParameter!, left.ToString(System.Globalization.CultureInfo.InvariantCulture));
    }

    /// <summary>
    /// One armed on-screen trigger.
    /// </summary>
    private sealed class Trigger
    {
        /// <summary>
        /// The screen text that fires it (already expanded); with regex=true, the pattern as written.
        /// </summary>
        public string Text { get; }

        /// <summary>
        /// The regular expression for ON ... regex=true; null for plain text.
        /// </summary>
        public Regex? Pattern { get; }

        /// <summary>
        /// The label its subroutine starts at.
        /// </summary>
        public string Label { get; }

        /// <summary>
        /// Index of the ON step that armed it, for the transcript.
        /// </summary>
        public int OnStepIndex { get; }

        /// <summary>
        /// False once it has fired, until its text has been seen gone from the screen: one
        /// appearance fires it once, however long the text stays.
        /// </summary>
        public bool Armed { get; set; } = true;

        public Trigger(string text, Regex? pattern, string label, int onStepIndex)
        {
            Text = text;
            Pattern = pattern;
            Label = label;
            OnStepIndex = onStepIndex;
        }
    }

    /// <summary>
    /// The index of the trigger with exactly this text, or -1.
    /// </summary>
    private static int FindTrigger(List<Trigger> triggers, string text)
    {
        for (int i = 0; i < triggers.Count; i++)
        {
            if (string.Equals(triggers[i].Text, text, StringComparison.Ordinal))
            {
                return i;
            }
        }
        return -1;
    }

    /// <summary>
    /// Reads the screen once and finds the first armed trigger whose text is on it. Every
    /// trigger whose text is gone is armed again.
    /// </summary>
    /// <returns>
    /// The index of the trigger that fires, or -1.
    /// </returns>
    private static async Task<int> FindFiredTriggerAsync(TerminalSession session, List<Trigger> triggers)
    {
        var screen = await session.ReadScreenAsync().ConfigureAwait(false);
        int fired = -1;
        for (int i = 0; i < triggers.Count; i++)
        {
            var trigger = triggers[i];
            bool present = trigger.Pattern == null
                ? screen.Text.IndexOf(trigger.Text, StringComparison.Ordinal) >= 0
                : trigger.Pattern.IsMatch(screen.Text);
            if (!present)
            {
                trigger.Armed = true;
            }
            else if (trigger.Armed && fired < 0)
            {
                trigger.Armed = false;
                fired = i;
            }
        }
        return fired;
    }

    /// <summary>
    /// Starts a trigger's subroutine: notes it in the transcript, pushes the step to come back
    /// to, and returns the label's step index as the new program counter.
    /// </summary>
    private static int FireTrigger(ParsedScript script, Trigger trigger, int resumeAt, Stack<int> returnStack,
        List<ScriptStepResult> transcript, IProgress<ScriptStepResult>? progress)
    {
        var note = new ScriptStepResult(script.Steps[trigger.OnStepIndex],
            CommandResult.Ok($"trigger: \"{trigger.Text}\" is on the screen - GOSUB {trigger.Label}"), showOutput: true);
        transcript.Add(note);
        progress?.Report(note);
        returnStack.Push(resumeAt);
        return script.Labels[trigger.Label];
    }

    /// <summary>
    /// Runs a wait command while looking at the screen for a trigger every
    /// <see cref="TriggerPollMs"/> milliseconds. When a trigger's text appears the wait is
    /// stopped.
    /// </summary>
    /// <returns>
    /// The wait's result and -1, or null and the index of the trigger that fired.
    /// </returns>
    private async Task<(CommandResult? Result, int Fired)> ExecuteWatchingTriggersAsync(string commandName,
        TerminalSession session, CommandArgs args, List<Trigger> triggers, CancellationToken token)
    {
        using var waitCts = CancellationTokenSource.CreateLinkedTokenSource(token);
        var wait = _registry.ExecuteAsync(commandName, session, args, waitCts.Token);
        while (true)
        {
            var finished = await Task.WhenAny(wait, Task.Delay(TriggerPollMs, token)).ConfigureAwait(false);
            if (finished == wait)
            {
                return (await wait.ConfigureAwait(false), -1);
            }
            token.ThrowIfCancellationRequested();

            int fired = await FindFiredTriggerAsync(session, triggers).ConfigureAwait(false);
            if (fired < 0)
            {
                continue;
            }

            waitCts.Cancel();
            try
            {
                var late = await wait.ConfigureAwait(false);
                if (late.Success)
                {
                    // The wait finished at the same moment: keep its result. The trigger has
                    // fired already (it is disarmed), so give it back its chance.
                    triggers[fired].Armed = true;
                    return (late, -1);
                }
            }
            catch (OperationCanceledException) when (!token.IsCancellationRequested)
            {
                // Stopped by us, for the trigger. Expected.
            }
            return (null, fired);
        }
    }

    /// <summary>
    /// Evaluates an IF or WHILE condition. Both operands are variable-expanded first.
    /// == and != are ordinal (case-sensitive — SINTRAN talks uppercase and the
    /// difference matters); CONTAINS is ordinal too; MATCHES is a .NET regex;
    /// the four number comparisons (less, greater, less or equal, greater or equal) compare
    /// whole numbers and fail when either side is not one.
    /// </summary>
    private static bool TryEvaluateCondition(ScriptContext context, ScriptStep step, out bool holds, out string? error)
    {
        var left = context.Expand(step.SetName!);
        var right = context.Expand(step.SetValue!);
        error = null;
        holds = false;
        string op = step.IfOperator!;
        if (op == "<" || op == ">" || op == "<=" || op == ">=")
        {
            if (!ScriptFunctions.TryParseWholeNumber(left, out long a))
            {
                error = $"'{left}' is not a whole number, so it cannot be compared with {op}";
                return false;
            }
            if (!ScriptFunctions.TryParseWholeNumber(right, out long b))
            {
                error = $"'{right}' is not a whole number, so it cannot be compared with {op}";
                return false;
            }
            holds = op switch
            {
                "<" => a < b,
                ">" => a > b,
                "<=" => a <= b,
                _ => a >= b
            };
            return true;
        }
        switch (op)
        {
            case "==":
                holds = string.Equals(left, right, StringComparison.Ordinal);
                return true;
            case "!=":
                holds = !string.Equals(left, right, StringComparison.Ordinal);
                return true;
            case "CONTAINS":
                holds = left.IndexOf(right, StringComparison.Ordinal) >= 0;
                return true;
            case "MATCHES":
                holds = System.Text.RegularExpressions.Regex.IsMatch(left, right);
                return true;
            default:
                // The parser refuses any other operator; reaching here means a step built
                // without it. Say so rather than treat it as false.
                error = $"'{op}' is not a condition operator";
                return false;
        }
    }
}
