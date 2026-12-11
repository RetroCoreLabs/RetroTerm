//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Threading;
using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Emulators;
using Xunit;

namespace RetroTerm.Tests.Commands;

/// <summary>
/// LOCALKEY, ZOOM and PASTE - the three commands that act on the terminal WINDOW.
/// </summary>
/// <remarks>
/// <para><b>Why they exist</b></para>
/// Every other command ends at <c>TerminalSession.SendInputAsync</c>, which puts bytes on the
/// connection. Three things the terminal decides for itself could therefore not be driven at all:
/// the ReGIS graphics input cursor, the display zoom, and the paste path. Those were three of the
/// four cases still being handed to a person to judge by eye.
/// <para><b>What is covered here, and what is not</b></para>
/// The commands' own behaviour: what they hand to the desktop, what they refuse, and what they
/// report. Whether the desktop then really moves a crosshair is a question about the canvas, and it
/// is answered by <c>RegisGraphicsInputKeyTests</c> - whose own key helpers now call the same
/// production method the LOCALKEY delegate does.
/// </remarks>
public class LocalInputCommandTests
{
    /// <summary>
    /// A session to hang the commands off. Nothing is drawn - the delegates are stand-ins.
    /// </summary>
    /// <returns>
    /// The session.
    /// </returns>
    private static TerminalSession NewSession()
        => new TerminalSession(new VT100Emulator(80, 24), "LocalInputTest");

    /// <summary>
    /// Runs one command with the given arguments.
    /// </summary>
    /// <param name="command">
    /// The command under test.
    /// </param>
    /// <param name="values">
    /// The arguments, as both surfaces deliver them - text.
    /// </param>
    /// <returns>
    /// What the command reported.
    /// </returns>
    private static CommandResult Run(ISessionCommand command, Dictionary<string, string> values)
        => command.ExecuteAsync(NewSession(), new CommandArgs(values), CancellationToken.None)
            .GetAwaiter().GetResult();

    // ─────────────────────────────────────────────────────────────
    // LOCALKEY
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void AnArrowKeyIsHandedToTheWindowWithItsShiftState()
    {
        // Shift is not decoration here. Chapter 15 of the VT330/VT340 Programmer Reference: a plain
        // arrow moves the ReGIS input cursor one pixel and a shifted one moves it ten. A command
        // that dropped the shift would move the crosshair a tenth as far and look almost right.
        string? seenKey = null;
        bool seenShift = false;

        var command = new LocalKeyCommand((session, key, shift) =>
        {
            seenKey = key;
            seenShift = shift;
            return null;
        });

        var result = Run(command, new Dictionary<string, string>
        {
            ["key"] = "Left",
            ["shift"] = "true"
        });

        Assert.True(result.Success, result.Error);
        Assert.Equal("Left", seenKey);
        Assert.True(seenShift);
    }

    [Fact]
    public void ShiftDefaultsToNotHeld()
    {
        bool seenShift = true;

        var command = new LocalKeyCommand((session, key, shift) =>
        {
            seenShift = shift;
            return null;
        });

        var result = Run(command, new Dictionary<string, string> { ["key"] = "Right" });

        Assert.True(result.Success, result.Error);
        Assert.False(seenShift);
    }

    [Fact]
    public void TheWindowsOwnComplaintIsPassedStraightBack()
    {
        // An unknown key name is the desktop's to detect, because only the desktop knows what names
        // exist. Saying which name failed beats a generic refusal.
        var command = new LocalKeyCommand((session, key, shift) => "unknown key name 'Wiggle'");

        var result = Run(command, new Dictionary<string, string> { ["key"] = "Wiggle" });

        Assert.False(result.Success);
        Assert.Contains("Wiggle", result.Error!);
    }

    [Fact]
    public void AnEmptyKeyIsRefusedBeforeTheWindowIsTouched()
    {
        bool delivered = false;

        var command = new LocalKeyCommand((session, key, shift) => { delivered = true; return null; });

        var result = Run(command, new Dictionary<string, string> { ["key"] = "" });

        Assert.False(result.Success);
        Assert.False(delivered, "nothing should reach the window when there is no key");
    }

    // ─────────────────────────────────────────────────────────────
    // MOUSECLICK
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void AClickIsHandedToTheWindowWithItsPointButtonAndShift()
    {
        int seenX = -1, seenY = -1;
        string? seenButton = null;
        bool seenShift = false;

        var command = new MouseClickCommand((session, x, y, button, shift) =>
        {
            seenX = x ?? -1;
            seenY = y ?? -1;
            seenButton = button;
            seenShift = shift;
            return null;
        });

        var result = Run(command, new Dictionary<string, string>
        {
            ["x"] = "400",
            ["y"] = "300",
            ["button"] = "Right",
            ["shift"] = "true"
        });

        Assert.True(result.Success, result.Error);
        Assert.Equal(400, seenX);
        Assert.Equal(300, seenY);
        Assert.Equal("right", seenButton);
        Assert.True(seenShift);
    }

    [Fact]
    public void TheButtonDefaultsToLeft()
    {
        string? seenButton = null;
        var command = new MouseClickCommand((session, x, y, button, shift) => { seenButton = button; return null; });

        var result = Run(command, new Dictionary<string, string> { ["x"] = "1", ["y"] = "2" });

        Assert.True(result.Success, result.Error);
        Assert.Equal("left", seenButton);
    }

    [Fact]
    public void AnUnknownButtonIsRefusedBeforeTheWindowIsTouched()
    {
        bool delivered = false;
        var command = new MouseClickCommand((session, x, y, button, shift) => { delivered = true; return null; });

        var result = Run(command, new Dictionary<string, string> { ["x"] = "1", ["y"] = "2", ["button"] = "fourth" });

        Assert.False(result.Success);
        Assert.Contains("fourth", result.Error!);
        Assert.False(delivered);
    }

    [Fact]
    public void AClickWithNoPointIsHandedOnAsWhereThePointerIs()
    {
        int? seenX = 5, seenY = 5;
        var command = new MouseClickCommand((session, x, y, button, shift) => { seenX = x; seenY = y; return null; });

        var result = Run(command, new Dictionary<string, string> { ["button"] = "middle" });

        Assert.True(result.Success, result.Error);
        Assert.Null(seenX);
        Assert.Null(seenY);
    }

    [Fact]
    public void AClickWithXButNoYIsRefused()
    {
        var command = new MouseClickCommand((session, x, y, button, shift) => null);

        var result = Run(command, new Dictionary<string, string> { ["x"] = "10" });

        Assert.False(result.Success);
    }

    // ─────────────────────────────────────────────────────────────
    // MOUSEMOVE
    // ─────────────────────────────────────────────────────────────

    /// <summary>
    /// A pointer-position stub: no pointer yet.
    /// </summary>
    /// <param name="session">
    /// Ignored.
    /// </param>
    /// <param name="x">
    /// Always 0.
    /// </param>
    /// <param name="y">
    /// Always 0.
    /// </param>
    /// <returns>
    /// False.
    /// </returns>
    private static bool NoPointer(TerminalSession session, out double x, out double y)
    {
        x = 0;
        y = 0;
        return false;
    }

    /// <summary>
    /// A pointer-position stub: the pointer is at 100,100.
    /// </summary>
    /// <param name="session">
    /// Ignored.
    /// </param>
    /// <param name="x">
    /// Always 100.
    /// </param>
    /// <param name="y">
    /// Always 100.
    /// </param>
    /// <returns>
    /// True.
    /// </returns>
    private static bool PointerAt100(TerminalSession session, out double x, out double y)
    {
        x = 100;
        y = 100;
        return true;
    }

    [Fact]
    public void AMoveWithNoTimeIsOneJump()
    {
        var steps = new List<(double X, double Y)>();
        var command = new MouseMoveCommand((session, x, y) => { steps.Add((x, y)); return null; }, NoPointer);

        var result = Run(command, new Dictionary<string, string> { ["x"] = "400", ["y"] = "300" });

        Assert.True(result.Success, result.Error);
        Assert.Single(steps);
        Assert.Equal((400.0, 300.0), steps[0]);
    }

    [Fact]
    public void ATimedMoveGoesInEvenStepsAlongTheLineAndEndsOnThePoint()
    {
        // 160 ms at one step per 16 ms is ten steps; at an even speed each covers a tenth of the
        // way from 100,100 to 300,200.
        var steps = new List<(double X, double Y)>();
        var command = new MouseMoveCommand((session, x, y) => { steps.Add((x, y)); return null; }, PointerAt100);

        var result = Run(command, new Dictionary<string, string> { ["x"] = "300", ["y"] = "200", ["time"] = "160" });

        Assert.True(result.Success, result.Error);
        Assert.Equal(10, steps.Count);
        Assert.Equal(120.0, steps[0].X, 6);
        Assert.Equal(110.0, steps[0].Y, 6);
        Assert.Equal(200.0, steps[4].X, 6);
        Assert.Equal((300.0, 200.0), steps[9]);
    }

    [Fact]
    public void ASlowMoveBeforeThePointerHasBeenThereIsRefused()
    {
        bool moved = false;
        var command = new MouseMoveCommand((session, x, y) => { moved = true; return null; }, NoPointer);

        var result = Run(command, new Dictionary<string, string> { ["x"] = "300", ["y"] = "200", ["time"] = "100" });

        Assert.False(result.Success);
        Assert.False(moved);
    }

    [Fact]
    public void AMoveAsAPersonStartsAndEndsSlowlyAndTakesLongerForLongerMoves()
    {
        // Slow at the ends, fastest in the middle.
        double first = MouseMoveCommand.Progress(0.1, likeAPerson: true);
        double middle = MouseMoveCommand.Progress(0.55, likeAPerson: true) - MouseMoveCommand.Progress(0.45, likeAPerson: true);
        Assert.True(first < 0.1, "the first tenth of the time covers less than a tenth of the way");
        Assert.True(middle > 0.1, "the middle tenth covers more than a tenth");
        Assert.Equal(1.0, MouseMoveCommand.Progress(1.0, likeAPerson: true));

        Assert.True(MouseMoveCommand.HumanMoveMilliseconds(1300) > MouseMoveCommand.HumanMoveMilliseconds(300));
        Assert.Equal(0, MouseMoveCommand.HumanMoveMilliseconds(0));
    }

    [Fact]
    public void TimeBelowMinusOneIsRefused()
    {
        var command = new MouseMoveCommand((session, x, y) => null, PointerAt100);

        var result = Run(command, new Dictionary<string, string> { ["x"] = "3", ["y"] = "2", ["time"] = "-5" });

        Assert.False(result.Success);
    }

    // ─────────────────────────────────────────────────────────────
    // ZOOM
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void ZoomWithNoArgumentsReadsTheMagnificationAndChangesNothing()
    {
        // The reporting case matters as much as the setting case: something driving the terminal has
        // to be able to find out where the zoom IS before deciding anything about the picture.
        int? seenPercent = -1;
        int seenStep = -1;

        var command = new ZoomCommand((TerminalSession session, int? percent, int step, out int now) =>
        {
            seenPercent = percent;
            seenStep = step;
            now = 175;
            return null;
        });

        var result = Run(command, new Dictionary<string, string>());

        Assert.True(result.Success, result.Error);
        Assert.Null(seenPercent);
        Assert.Equal(0, seenStep);
        Assert.Contains("175", result.Output!);
    }

    [Fact]
    public void ZoomReportsThePercentageInForceAfterTheChange()
    {
        var command = new ZoomCommand((TerminalSession session, int? percent, int step, out int now) =>
        {
            now = percent ?? 100;
            return null;
        });

        var result = Run(command, new Dictionary<string, string> { ["percent"] = "300" });

        Assert.True(result.Success, result.Error);
        Assert.Contains("300", result.Output!);
    }

    [Fact]
    public void GivingBothPercentAndStepIsRefusedRatherThanGuessedAt()
    {
        // Letting one silently win would make a mistyped script do the wrong thing quietly, which
        // is worse than failing: the picture would be at some magnification nobody asked for and
        // the transcript would say the step succeeded.
        bool called = false;

        var command = new ZoomCommand((TerminalSession session, int? percent, int step, out int now) =>
        {
            called = true;
            now = 100;
            return null;
        });

        var result = Run(command, new Dictionary<string, string>
        {
            ["percent"] = "200",
            ["step"] = "1"
        });

        Assert.False(result.Success);
        Assert.False(called, "a refused command must not reach the window at all");
    }

    [Fact]
    public void ZoomPassesTheStepThroughWithItsSign()
    {
        int seenStep = 0;

        var command = new ZoomCommand((TerminalSession session, int? percent, int step, out int now) =>
        {
            seenStep = step;
            now = 75;
            return null;
        });

        var result = Run(command, new Dictionary<string, string> { ["step"] = "-2" });

        Assert.True(result.Success, result.Error);
        Assert.Equal(-2, seenStep);
    }

    // ─────────────────────────────────────────────────────────────
    // PASTE
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void PasteWithNoTextMeansTheSystemClipboard()
    {
        // Null and empty are different answers. Null says "use the clipboard"; an empty string
        // would say "paste nothing", and a command that folded them together would make the
        // clipboard route unreachable.
        bool called = false;
        string? seenText = "not null";

        var command = new PasteCommand((session, text) =>
        {
            called = true;
            seenText = text;
            return null;
        });

        var result = Run(command, new Dictionary<string, string>());

        Assert.True(result.Success, result.Error);
        Assert.True(called);
        Assert.Null(seenText);
        Assert.Contains("clipboard", result.Output!);
    }

    [Fact]
    public void NamedTextIsPastedAndItsLengthReported()
    {
        string? seenText = null;

        var command = new PasteCommand((session, text) => { seenText = text; return null; });

        var result = Run(command, new Dictionary<string, string> { ["text"] = "LIST-FILES" });

        Assert.True(result.Success, result.Error);
        Assert.Equal("LIST-FILES", seenText);
        Assert.Contains("10", result.Output!);
    }

    [Fact]
    public void ThePasteTextCarriesBackslashEscapes()
    {
        // The wrapped-line paste case is a paste that SPANS lines, so the notation for a line break
        // has to survive the trip. This is the same flag SEND's text carries, and it is declared on
        // the parameter so both surfaces honour it - the trap this repository fell into when SEND
        // swallowed a carriage return over MCP for weeks.
        var registry = new CommandRegistry();
        LocalInputCommands.RegisterAll(registry,
            (session, key, shift) => null,
            (TerminalSession session, int? percent, int step, out int now) => { now = 100; return null; },
            (session, text) => null,
            (session, x, y, button, shift) => null,
            (session, x, y) => null,
            NoPointer);

        Assert.True(registry.TryGet("PASTE", out var paste));
        Assert.NotNull(paste);

        var parameter = paste!.Parameters[0];
        Assert.Equal("text", parameter.Name);
        Assert.True(parameter.DecodeEscapes,
            "a paste that spans lines needs the line break to survive the MCP surface");
    }

    // ─────────────────────────────────────────────────────────────
    // Both surfaces
    // ─────────────────────────────────────────────────────────────

    [Fact]
    public void RegisteringGivesTheScriptDslAndMcpAllThreeCommands()
    {
        // One registration, two front ends. The script parser and the MCP tool list both read this
        // registry, so none of the three can exist on one surface and not the other.
        var registry = new CommandRegistry();

        LocalInputCommands.RegisterAll(registry,
            (session, key, shift) => null,
            (TerminalSession session, int? percent, int step, out int now) => { now = 100; return null; },
            (session, text) => null,
            (session, x, y, button, shift) => null,
            (session, x, y) => null,
            NoPointer);

        Assert.True(registry.TryGet("LOCALKEY", out var localKey));
        Assert.True(registry.TryGet("MOUSECLICK", out var mouseClick));
        Assert.True(registry.TryGet("MOUSEMOVE", out var mouseMove));
        Assert.NotNull(mouseClick);
        Assert.NotNull(mouseMove);
        Assert.True(registry.TryGet("ZOOM", out var zoom));
        Assert.True(registry.TryGet("PASTE", out var paste));

        Assert.NotNull(localKey);
        Assert.NotNull(zoom);
        Assert.NotNull(paste);

        // LOCALKEY's key is the one required argument of the three - a zoom with no arguments reads
        // the value and a paste with none uses the clipboard.
        Assert.True(localKey!.Parameters[0].Required);
        Assert.False(zoom!.Parameters[0].Required);
        Assert.False(paste!.Parameters[0].Required);
    }
}
