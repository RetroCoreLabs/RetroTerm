//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using RetroTerm.Core.Session;

namespace RetroTerm.Core.Commands.Builtin;

/// <summary>
/// Gives one keystroke to the terminal WINDOW rather than to the host.
/// </summary>
/// <param name="session">
/// The session whose window should receive the key.
/// </param>
/// <param name="key">
/// A key name (Left, Right, Up, Down, Enter, Escape, F1) or a single character to type.
/// </param>
/// <param name="shift">
/// Whether shift is held. ReGIS graphics input reads this: a shifted arrow moves ten pixels
/// instead of one.
/// </param>
/// <returns>
/// Null when the key was delivered, or a sentence saying why it was not.
/// </returns>
/// <remarks>
/// A named delegate supplied by the desktop layer, because only the desktop owns a window with a
/// key path in it. Core stays free of any dependency on Avalonia.
/// </remarks>
public delegate string? LocalKeyDelivery(TerminalSession session, string key, bool shift);

/// <summary>
/// Gives one mouse click to the terminal WINDOW, at a point on its terminal area.
/// </summary>
/// <param name="session">
/// The session whose window should receive the click.
/// </param>
/// <param name="x">
/// Pixels from the left edge of the terminal area, as SCREENSHOT area=terminal draws it; null
/// clicks where the pointer is now.
/// </param>
/// <param name="y">
/// Pixels from the top edge of the terminal area; null with <paramref name="x"/>.
/// </param>
/// <param name="button">
/// left, middle or right, already checked by the command.
/// </param>
/// <param name="shift">
/// Whether shift is held during the click.
/// </param>
/// <returns>
/// Null when the click was delivered, or a sentence saying why it was not.
/// </returns>
/// <remarks>
/// A named delegate supplied by the desktop layer, for the same reason as
/// <see cref="LocalKeyDelivery"/>: only the desktop owns a window with a pointer path in it.
/// </remarks>
public delegate string? LocalClickDelivery(TerminalSession session, int? x, int? y, string button, bool shift);

/// <summary>
/// Moves the pointer over the terminal WINDOW to one point, as one movement of a real mouse.
/// </summary>
/// <param name="session">
/// The session whose window the pointer moves over.
/// </param>
/// <param name="x">
/// Pixels from the left edge of the terminal area.
/// </param>
/// <param name="y">
/// Pixels from the top edge of the terminal area.
/// </param>
/// <returns>
/// Null when the move was delivered, or a sentence saying why it was not.
/// </returns>
public delegate string? LocalPointerStep(TerminalSession session, double x, double y);

/// <summary>
/// Says where the pointer is over the terminal WINDOW, as the last move or click left it.
/// </summary>
/// <param name="session">
/// The session whose window to ask.
/// </param>
/// <param name="x">
/// Pixels from the left edge of the terminal area.
/// </param>
/// <param name="y">
/// Pixels from the top edge of the terminal area.
/// </param>
/// <returns>
/// False when the pointer has not been over the terminal area yet.
/// </returns>
public delegate bool LocalPointerPosition(TerminalSession session, out double x, out double y);

/// <summary>
/// Reads, sets or steps the display zoom of one session's view.
/// </summary>
/// <param name="session">
/// The session whose view to zoom.
/// </param>
/// <param name="percent">
/// The percentage to set, or null to leave it alone.
/// </param>
/// <param name="step">
/// Steps up (positive) or down (negative) the shared ladder; zero to leave it alone.
/// </param>
/// <param name="nowPercent">
/// The zoom in force after the change, which is what the caller wanted to know.
/// </param>
/// <returns>
/// Null when the zoom was read or changed, or a sentence saying why it was not.
/// </returns>
public delegate string? DisplayZoomChange(TerminalSession session, int? percent, int step, out int nowPercent);

/// <summary>
/// Pastes text into one session the way the Paste menu item does.
/// </summary>
/// <param name="session">
/// The session to paste into.
/// </param>
/// <param name="text">
/// The text to paste, or null to use whatever is on the system clipboard.
/// </param>
/// <returns>
/// Null when the paste happened, or a sentence saying why it did not.
/// </returns>
public delegate string? LocalPaste(TerminalSession session, string? text);

/// <summary>
/// LOCALKEY - a keystroke that goes to the terminal window, not down the wire.
/// </summary>
/// <remarks>
/// <para><b>Why this exists, 27 August 2026</b></para>
/// <c>SEND</c>, <c>SENDRAW</c> and <c>SENDKEY</c> all end at
/// <c>TerminalSession.SendInputAsync</c>, which puts bytes on the connection. That covers
/// everything the HOST can see and nothing the WINDOW does on its own - and some of what the
/// window does on its own is the behaviour under test.
/// <para><b>What is only reachable this way</b></para>
/// ReGIS one-shot graphics input is the sharp case. Chapter 15 of the VT330/VT340 Programmer
/// Reference has the arrow keys moving the input cursor and any other key answering the host with
/// a position report; all of that is decided in the terminal, so an arrow sent down the wire moves
/// nothing. The zoom shortcuts (control and plus, minus, zero) are the same shape.
/// <para><b>A character or a key name</b></para>
/// One printable character is typed as text, because a position report has to carry the character
/// the operator actually pressed and only the keyboard layout knows what a key produces. Anything
/// longer is a key name, resolved by the desktop layer.
/// </remarks>
public sealed class LocalKeyCommand : ISessionCommand
{
    private readonly LocalKeyDelivery _deliver;

    /// <summary>
    /// Builds the command around the desktop's key path.
    /// </summary>
    /// <param name="deliver">
    /// What actually hands the key to the window.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="deliver"/> is null.
    /// </exception>
    public LocalKeyCommand(LocalKeyDelivery deliver)
    {
        _deliver = deliver ?? throw new ArgumentNullException(nameof(deliver));
    }

    /// <summary>
    /// The command's name in the script DSL.
    /// </summary>
    public string Name => "LOCALKEY";
    public bool TypesIntoTheTab => true;

    /// <summary>
    /// One line for the generated help.
    /// </summary>
    public string Summary => "Press a key AT THE TERMINAL rather than sending it to the host - "
        + "the ReGIS graphics input cursor and the zoom shortcuts are only reachable this way";

    /// <summary>
    /// A usable example for the generated help.
    /// </summary>
    public string Example => "LOCALKEY key=Left shift=true";

    /// <summary>
    /// Whether the command writes a line of output.
    /// </summary>
    public bool ProducesOutput => true;

    /// <summary>
    /// The parameters, read by the script parser and the MCP tool list alike.
    /// </summary>
    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("key", CommandParameterType.String, required: true, defaultValue: null,
            "Key name (Left, Right, Up, Down, Enter, Escape, F1, Add, Subtract, D0) or a single "
            + "character to type"),
        new CommandParameter("shift", CommandParameterType.Bool, required: false, defaultValue: "false",
            "Hold shift - a shifted arrow moves the ReGIS input cursor ten pixels instead of one")
    };

    /// <summary>
    /// Hands the key to the window.
    /// </summary>
    /// <param name="session">
    /// The session whose window receives it.
    /// </param>
    /// <param name="args">
    /// The parsed arguments.
    /// </param>
    /// <param name="cancellationToken">
    /// Not used - a keystroke is immediate.
    /// </param>
    /// <returns>
    /// What was pressed, or why it could not be.
    /// </returns>
    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args,
        CancellationToken cancellationToken)
    {
        var key = args.GetString("key")!;
        if (string.IsNullOrEmpty(key))
        {
            return Task.FromResult(CommandResult.Fail("key is empty"));
        }

        bool shift = args.GetBool("shift", false);

        var problem = _deliver(session, key, shift);
        if (problem != null)
        {
            return Task.FromResult(CommandResult.Fail(problem));
        }

        return Task.FromResult(CommandResult.Ok(shift
            ? "pressed shift+" + key + " at the terminal"
            : "pressed " + key + " at the terminal"));
    }

    /// <summary>
    /// Adds the command to a registry, which gives both the script DSL and MCP the same thing.
    /// </summary>
    /// <param name="registry">
    /// The registry to add to.
    /// </param>
    /// <param name="deliver">
    /// The desktop's key path.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="registry"/> is null.
    /// </exception>
    public static void RegisterAll(CommandRegistry registry, LocalKeyDelivery deliver)
    {
        if (registry == null) throw new ArgumentNullException(nameof(registry));
        registry.Register(new LocalKeyCommand(deliver));
    }
}

/// <summary>
/// MOUSECLICK - a mouse click on the terminal window at given coordinates, with a given button.
/// </summary>
/// <remarks>
/// <para><b>Why this exists, 11 December 2026</b></para>
/// Asked for by Ronny after checking the Tektronix click page by hand: a Tektronix pick (ESC SUB)
/// on an XTERM tab answers with the button that was pressed (l, m or r), the TDV 2200 light pen
/// is the right button, a 3270 places its cursor with the left one, and a host tracking the mouse
/// gets every button. None of that could be driven from a script or over MCP; LOCALKEY only
/// reaches what the keyboard reaches.
/// <para><b>The coordinates</b></para>
/// Pixels on the terminal area, counted from its top-left corner, the same picture SCREENSHOT
/// area=terminal saves. So a point read off a screenshot can be clicked as it is.
/// <para><b>Press and release</b></para>
/// The desktop raises a real press and then a real release on the canvas, so every handler the
/// mouse goes through runs unchanged.
/// </remarks>
public sealed class MouseClickCommand : ISessionCommand
{
    private readonly LocalClickDelivery _deliver;

    /// <summary>
    /// Builds the command around the desktop's pointer path.
    /// </summary>
    /// <param name="deliver">
    /// What actually hands the click to the window.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="deliver"/> is null.
    /// </exception>
    public MouseClickCommand(LocalClickDelivery deliver)
    {
        _deliver = deliver ?? throw new ArgumentNullException(nameof(deliver));
    }

    /// <summary>
    /// The command's name in the script DSL.
    /// </summary>
    public string Name => "MOUSECLICK";

    /// <summary>
    /// A click acts on the tab like typing does.
    /// </summary>
    public bool TypesIntoTheTab => true;

    /// <summary>
    /// One line for the generated help.
    /// </summary>
    public string Summary => "Click the mouse AT THE TERMINAL at x,y (pixels on the terminal area, as "
        + "SCREENSHOT area=terminal saves it) with the left, middle or right button";

    /// <summary>
    /// A usable example for the generated help.
    /// </summary>
    public string Example => "MOUSECLICK x=400 y=300 button=left";

    /// <summary>
    /// Whether the command writes a line of output.
    /// </summary>
    public bool ProducesOutput => true;

    /// <summary>
    /// The parameters, read by the script parser and the MCP tool list alike.
    /// </summary>
    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("x", CommandParameterType.Int, required: false, defaultValue: null,
            "Pixels from the left edge of the terminal area (the picture SCREENSHOT area=terminal saves); "
            + "leave x and y out to click where the pointer is now"),
        new CommandParameter("y", CommandParameterType.Int, required: false, defaultValue: null,
            "Pixels from the top edge of the terminal area; leave out with x"),
        new CommandParameter("button", CommandParameterType.String, required: false, defaultValue: "left",
            "Which button: left, middle or right"),
        new CommandParameter("shift", CommandParameterType.Bool, required: false, defaultValue: "false",
            "Hold shift during the click - a shifted pick on an XTERM Tektronix screen sends L, M or R")
    };

    /// <summary>
    /// Hands the click to the window.
    /// </summary>
    /// <param name="session">
    /// The session whose window receives it.
    /// </param>
    /// <param name="args">
    /// The parsed arguments.
    /// </param>
    /// <param name="cancellationToken">
    /// Not used - a click is immediate.
    /// </param>
    /// <returns>
    /// What was clicked, or why it could not be.
    /// </returns>
    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args,
        CancellationToken cancellationToken)
    {
        // Both given, or neither (Ronny, 11 December 2026: leaving them out clicks where the pointer
        // is). One without the other is a mistake, and guessing the other would hide it.
        bool hasX = args.Contains("x");
        bool hasY = args.Contains("y");
        if (hasX != hasY)
        {
            return Task.FromResult(CommandResult.Fail(
                "give both x and y, or neither to click where the pointer is now"));
        }

        int? x = hasX ? args.GetInt("x", -1) : null;
        int? y = hasY ? args.GetInt("y", -1) : null;
        if (x < 0 || y < 0)
        {
            return Task.FromResult(CommandResult.Fail("x and y must be 0 or more"));
        }

        var button = (args.GetString("button") ?? "left").ToLowerInvariant();
        if (button != "left" && button != "middle" && button != "right")
        {
            return Task.FromResult(CommandResult.Fail(
                "unknown button '" + button + "' - use left, middle or right"));
        }

        bool shift = args.GetBool("shift", false);

        var problem = _deliver(session, x, y, button, shift);
        if (problem != null)
        {
            return Task.FromResult(CommandResult.Fail(problem));
        }

        return Task.FromResult(CommandResult.Ok("clicked " + (shift ? "shift+" : "") + button + " "
            + (x.HasValue
                ? "at " + x.Value.ToString(CultureInfo.InvariantCulture) + "," + y!.Value.ToString(CultureInfo.InvariantCulture)
                : "where the pointer is")));
    }
}

/// <summary>
/// MOUSEMOVE - move the pointer over the terminal window to x,y: at once, in a given time, or as a
/// person would.
/// </summary>
/// <remarks>
/// <para><b>Why this exists, 11 December 2026</b></para>
/// Asked for by Ronny, to test that what is drawn follows the pointer - the Tektronix cross-hair
/// on an XTERM tab follows the mouse, and a host tracking all motion (mode 1003) is sent every
/// move. A click alone jumps; only a move in steps shows the following.
/// <para><b>How long it takes - Ronny's choice</b></para>
/// <c>time</c> in milliseconds: he chose it because a person knows how long a move should take
/// even when they do not know how many pixels it covers. Left out, the pointer jumps in one move.
/// <c>time=-1</c> moves as a person would: see <see cref="HumanMoveMilliseconds"/>.
/// <para><b>The steps</b></para>
/// One move every <see cref="StepMilliseconds"/>, about one screen refresh, so each step can be
/// drawn. The command returns when the pointer has arrived, so a SCREENSHOT after it shows the end.
/// </remarks>
public sealed class MouseMoveCommand : ISessionCommand
{
    /// <summary>
    /// Time between two steps of a slow move: about one refresh of a 60 Hz screen.
    /// </summary>
    public const int StepMilliseconds = 16;

    private readonly LocalPointerStep _step;
    private readonly LocalPointerPosition _where;

    /// <summary>
    /// Builds the command around the desktop's pointer path.
    /// </summary>
    /// <param name="step">
    /// What moves the pointer one step.
    /// </param>
    /// <param name="where">
    /// What says where the pointer is.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when either is null.
    /// </exception>
    public MouseMoveCommand(LocalPointerStep step, LocalPointerPosition where)
    {
        _step = step ?? throw new ArgumentNullException(nameof(step));
        _where = where ?? throw new ArgumentNullException(nameof(where));
    }

    /// <summary>
    /// The command's name in the script DSL.
    /// </summary>
    public string Name => "MOUSEMOVE";

    /// <summary>
    /// A move acts on the tab like typing does.
    /// </summary>
    public bool TypesIntoTheTab => true;

    /// <summary>
    /// One line for the generated help.
    /// </summary>
    public string Summary => "Move the mouse AT THE TERMINAL to x,y (pixels on the terminal area): at once, "
        + "in time milliseconds, or with time=-1 as a person would";

    /// <summary>
    /// A usable example for the generated help.
    /// </summary>
    public string Example => "MOUSEMOVE x=400 y=300 time=2000";

    /// <summary>
    /// Whether the command writes a line of output.
    /// </summary>
    public bool ProducesOutput => true;

    /// <summary>
    /// The parameters, read by the script parser and the MCP tool list alike.
    /// </summary>
    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("x", CommandParameterType.Int, required: true, defaultValue: null,
            "Pixels from the left edge of the terminal area (the picture SCREENSHOT area=terminal saves)"),
        new CommandParameter("y", CommandParameterType.Int, required: true, defaultValue: null,
            "Pixels from the top edge of the terminal area"),
        new CommandParameter("time", CommandParameterType.Int, required: false, defaultValue: null,
            "How long the move takes in milliseconds; leave out to jump there at once; -1 moves as a "
            + "person would (slow start and finish, longer for a longer move)")
    };

    /// <summary>
    /// How long a person takes to move the pointer a distance, in milliseconds.
    /// </summary>
    /// <param name="distance">
    /// The distance in pixels.
    /// </param>
    /// <returns>
    /// The time.
    /// </returns>
    /// <remarks>
    /// Fitts's law (Fitts, 1954), the usual model for pointing: time = a + b * log2(distance /
    /// width + 1). The constants here are CHOSEN, not measured: a = 100 ms, b = 150 ms per bit and a
    /// 20 pixel target, which give about 0.6 s across a 300 pixel gap and 0.9 s across 1300. Change
    /// them if a measured hand says otherwise.
    /// </remarks>
    public static int HumanMoveMilliseconds(double distance)
    {
        if (distance <= 0) return 0;
        return (int)Math.Round(100.0 + 150.0 * Math.Log(distance / 20.0 + 1.0, 2.0));
    }

    /// <summary>
    /// How far along the line the pointer is at a fraction of the move's time.
    /// </summary>
    /// <param name="t">
    /// The fraction of the time gone, 0 to 1.
    /// </param>
    /// <param name="likeAPerson">
    /// True for a slow start and finish (smoothstep, 3t² - 2t³), as a hand speeds up and then
    /// slows onto the target; false for an even speed.
    /// </param>
    /// <returns>
    /// The fraction of the distance covered, 0 to 1.
    /// </returns>
    public static double Progress(double t, bool likeAPerson)
    {
        if (t <= 0) return 0;
        if (t >= 1) return 1;
        return likeAPerson ? t * t * (3.0 - 2.0 * t) : t;
    }

    /// <summary>
    /// Moves the pointer.
    /// </summary>
    /// <param name="session">
    /// The session whose window the pointer moves over.
    /// </param>
    /// <param name="args">
    /// The parsed arguments.
    /// </param>
    /// <param name="cancellationToken">
    /// Stops a slow move part way.
    /// </param>
    /// <returns>
    /// Where the pointer went and how long it took, or why it could not.
    /// </returns>
    public async Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args,
        CancellationToken cancellationToken)
    {
        int x = args.GetInt("x", -1);
        int y = args.GetInt("y", -1);
        if (x < 0 || y < 0)
        {
            return CommandResult.Fail("x and y must be 0 or more");
        }

        string at = x.ToString(CultureInfo.InvariantCulture) + "," + y.ToString(CultureInfo.InvariantCulture);

        if (!args.Contains("time"))
        {
            var jumpProblem = _step(session, x, y);
            return jumpProblem != null ? CommandResult.Fail(jumpProblem) : CommandResult.Ok("moved to " + at);
        }

        int time = args.GetInt("time", 0);
        if (time < -1)
        {
            return CommandResult.Fail("time must be 0 or more milliseconds, or -1 to move as a person would");
        }

        // A slow move needs a start. Before the pointer has ever been over the terminal area there is
        // none, and inventing one (the centre, the corner) would draw a path nobody asked for.
        if (!_where(session, out double fromX, out double fromY))
        {
            return CommandResult.Fail("the pointer has not been over the terminal area yet - "
                + "jump there first with MOUSEMOVE and no time, or click");
        }

        bool likeAPerson = time == -1;
        double dx = x - fromX;
        double dy = y - fromY;
        if (likeAPerson)
        {
            time = HumanMoveMilliseconds(Math.Sqrt(dx * dx + dy * dy));
        }

        int steps = Math.Max(1, (time + StepMilliseconds - 1) / StepMilliseconds);
        var clock = System.Diagnostics.Stopwatch.StartNew();
        for (int i = 1; i <= steps; i++)
        {
            double p = Progress((double)i / steps, likeAPerson);
            var problem = _step(session, fromX + dx * p, fromY + dy * p);
            if (problem != null)
            {
                return CommandResult.Fail(problem);
            }

            if (i < steps)
            {
                // Wait for this step's place on the clock, not a fixed delay, so time spent drawing
                // does not add up into a move that runs long.
                long due = (long)i * time / steps;
                long wait = due - clock.ElapsedMilliseconds;
                if (wait > 0)
                {
                    await Task.Delay((int)wait, cancellationToken).ConfigureAwait(false);
                }
            }
        }

        return CommandResult.Ok("moved to " + at + " in " + steps.ToString(CultureInfo.InvariantCulture)
            + " steps over " + clock.ElapsedMilliseconds.ToString(CultureInfo.InvariantCulture) + " ms"
            + (likeAPerson ? " (as a person, " + time.ToString(CultureInfo.InvariantCulture) + " ms planned)" : ""));
    }
}

/// <summary>
/// ZOOM - read, set or step the magnification of one session's view.
/// </summary>
/// <remarks>
/// <para><b>Why a command and not a preference</b></para>
/// The zoom is a property of the VIEW, not of the connection, and it changes what the reader sees
/// without changing a single byte on the wire. Until this command existed the only ways to reach it
/// were the keyboard shortcut and the dropdown, so anything driving the terminal could neither set
/// it nor find out what it was - and the 300 percent case had to be judged by a person.
/// <para><b>The ladder is shared</b></para>
/// Stepping walks <c>TerminalCanvas.ZoomSteps</c>, the same 50 to 400 ladder the dropdown offers,
/// so a script and a reader cannot end up on different numbers. Setting a percentage is not
/// restricted to the ladder, because the value is a magnification and any of them is meaningful.
/// </remarks>
public sealed class ZoomCommand : ISessionCommand
{
    private readonly DisplayZoomChange _zoom;

    /// <summary>
    /// Builds the command around the desktop's view.
    /// </summary>
    /// <param name="zoom">
    /// What actually reads and changes the magnification.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="zoom"/> is null.
    /// </exception>
    public ZoomCommand(DisplayZoomChange zoom)
    {
        _zoom = zoom ?? throw new ArgumentNullException(nameof(zoom));
    }

    /// <summary>
    /// The command's name in the script DSL.
    /// </summary>
    public string Name => "ZOOM";

    /// <summary>
    /// One line for the generated help.
    /// </summary>
    public string Summary => "Read, set or step the display zoom (50 to 400 percent); no arguments reports it";

    /// <summary>
    /// A usable example for the generated help.
    /// </summary>
    public string Example => "ZOOM percent=300";

    /// <summary>
    /// Whether the command writes a line of output.
    /// </summary>
    public bool ProducesOutput => true;

    /// <summary>
    /// The parameters, read by the script parser and the MCP tool list alike.
    /// </summary>
    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("percent", CommandParameterType.Int, required: false, defaultValue: null,
            "Magnification to set, 50 to 400; 100 is the normal view and hands sizing back to the window"),
        new CommandParameter("step", CommandParameterType.Int, required: false, defaultValue: null,
            "Move this many places up (positive) or down (negative) the shared zoom ladder")
    };

    /// <summary>
    /// Reads or changes the zoom.
    /// </summary>
    /// <param name="session">
    /// The session whose view to act on.
    /// </param>
    /// <param name="args">
    /// The parsed arguments.
    /// </param>
    /// <param name="cancellationToken">
    /// Not used - a zoom change is immediate.
    /// </param>
    /// <returns>
    /// The zoom now in force, or why it could not be changed.
    /// </returns>
    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args,
        CancellationToken cancellationToken)
    {
        bool hasPercent = args.Contains("percent");
        bool hasStep = args.Contains("step");

        // Both at once is a script bug, not something to guess at. Silently letting one win would
        // make a mistyped script do the wrong thing quietly, which is the worst of the outcomes.
        if (hasPercent && hasStep)
        {
            return Task.FromResult(CommandResult.Fail(
                "give percent or step, not both - they would fight over the same value"));
        }

        int? percent = hasPercent ? args.GetInt("percent", 0) : (int?)null;
        int step = hasStep ? args.GetInt("step", 0) : 0;

        var problem = _zoom(session, percent, step, out int now);
        if (problem != null)
        {
            return Task.FromResult(CommandResult.Fail(problem));
        }

        return Task.FromResult(CommandResult.Ok(
            "zoom is " + now.ToString(CultureInfo.InvariantCulture) + " percent"));
    }

    /// <summary>
    /// Adds the command to a registry, which gives both the script DSL and MCP the same thing.
    /// </summary>
    /// <param name="registry">
    /// The registry to add to.
    /// </param>
    /// <param name="zoom">
    /// The desktop's view.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="registry"/> is null.
    /// </exception>
    public static void RegisterAll(CommandRegistry registry, DisplayZoomChange zoom)
    {
        if (registry == null) throw new ArgumentNullException(nameof(registry));
        registry.Register(new ZoomCommand(zoom));
    }
}

/// <summary>
/// PASTE - put text into the session the way the Paste menu item does.
/// </summary>
/// <remarks>
/// <para><b>Not the same as SEND</b></para>
/// <c>SEND</c> writes bytes to the connection and nothing else. A paste goes through the terminal
/// first, so it picks up two things the wire cannot: the national character conversion for the
/// active ISO 646 variant, and bracketed paste wrapping when the host has asked for it. Testing
/// paste with <c>SEND</c> would test neither.
/// <para><b>Why the text can be given</b></para>
/// Naming the text makes a paste repeatable and leaves the reader's own clipboard alone. Leaving it
/// out uses the system clipboard, which is what a person does.
/// </remarks>
public sealed class PasteCommand : ISessionCommand
{
    private readonly LocalPaste _paste;

    /// <summary>
    /// Builds the command around the desktop's paste path.
    /// </summary>
    /// <param name="paste">
    /// What actually pastes.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="paste"/> is null.
    /// </exception>
    public PasteCommand(LocalPaste paste)
    {
        _paste = paste ?? throw new ArgumentNullException(nameof(paste));
    }

    /// <summary>
    /// The command's name in the script DSL.
    /// </summary>
    public string Name => "PASTE";
    public bool TypesIntoTheTab => true;

    /// <summary>
    /// One line for the generated help.
    /// </summary>
    public string Summary => "Paste text into the session the way the Paste menu does, with national "
        + "characters converted and bracketed paste applied";

    /// <summary>
    /// A usable example for the generated help.
    /// </summary>
    public string Example => "PASTE text=\"LIST-FILES\\r\"";

    /// <summary>
    /// Whether the command writes a line of output.
    /// </summary>
    public bool ProducesOutput => true;

    /// <summary>
    /// The parameters, read by the script parser and the MCP tool list alike.
    /// </summary>
    /// <remarks>
    /// The text carries the backslash escapes, like SEND's does: a pasted line ends in a carriage
    /// return, and a paste that spans lines is the whole point of the wrapped-line case.
    /// </remarks>
    public IReadOnlyList<CommandParameter> Parameters { get; } = new[]
    {
        new CommandParameter("text", CommandParameterType.String, required: false, defaultValue: null,
            "Text to paste; leave it out to paste whatever is on the system clipboard",
            decodeEscapes: true)
    };

    /// <summary>
    /// Pastes.
    /// </summary>
    /// <param name="session">
    /// The session to paste into.
    /// </param>
    /// <param name="args">
    /// The parsed arguments.
    /// </param>
    /// <param name="cancellationToken">
    /// Not used - a paste is immediate.
    /// </param>
    /// <returns>
    /// How much was pasted, or why it could not be.
    /// </returns>
    public Task<CommandResult> ExecuteAsync(TerminalSession session, CommandArgs args,
        CancellationToken cancellationToken)
    {
        var text = args.GetString("text");

        var problem = _paste(session, text);
        if (problem != null)
        {
            return Task.FromResult(CommandResult.Fail(problem));
        }

        return Task.FromResult(CommandResult.Ok(text == null
            ? "pasted the clipboard"
            : "pasted " + text.Length.ToString(CultureInfo.InvariantCulture) + " characters"));
    }

    /// <summary>
    /// Adds the command to a registry, which gives both the script DSL and MCP the same thing.
    /// </summary>
    /// <param name="registry">
    /// The registry to add to.
    /// </param>
    /// <param name="paste">
    /// The desktop's paste path.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="registry"/> is null.
    /// </exception>
    public static void RegisterAll(CommandRegistry registry, LocalPaste paste)
    {
        if (registry == null) throw new ArgumentNullException(nameof(registry));
        registry.Register(new PasteCommand(paste));
    }
}

/// <summary>
/// Registers the three commands that act on the terminal WINDOW instead of the connection.
/// </summary>
/// <remarks>
/// They are grouped because they share one cause: each drives something handled inside the
/// terminal, which no amount of sending bytes can reach. Before they existed, the ReGIS graphics
/// input cursor, the zoom and the paste path were the three parts of this program that could only
/// be judged by a person sitting in front of it.
/// </remarks>
public static class LocalInputCommands
{
    /// <summary>
    /// Adds LOCALKEY, ZOOM, PASTE, MOUSECLICK and MOUSEMOVE to a registry.
    /// </summary>
    /// <param name="registry">
    /// The registry to add to.
    /// </param>
    /// <param name="deliver">
    /// The desktop's key path.
    /// </param>
    /// <param name="zoom">
    /// The desktop's magnification.
    /// </param>
    /// <param name="paste">
    /// The desktop's paste path.
    /// </param>
    /// <param name="click">
    /// The desktop's pointer path, for MOUSECLICK.
    /// </param>
    /// <param name="step">
    /// The desktop's one-step pointer move, for MOUSEMOVE.
    /// </param>
    /// <param name="where">
    /// Where the desktop's pointer is, for MOUSEMOVE.
    /// </param>
    /// <exception cref="ArgumentNullException">
    /// Thrown when <paramref name="registry"/> is null.
    /// </exception>
    public static void RegisterAll(CommandRegistry registry, LocalKeyDelivery deliver,
        DisplayZoomChange zoom, LocalPaste paste, LocalClickDelivery click,
        LocalPointerStep step, LocalPointerPosition where)
    {
        if (registry == null) throw new ArgumentNullException(nameof(registry));

        LocalKeyCommand.RegisterAll(registry, deliver);
        ZoomCommand.RegisterAll(registry, zoom);
        PasteCommand.RegisterAll(registry, paste);
        registry.Register(new MouseClickCommand(click));
        registry.Register(new MouseMoveCommand(step, where));
    }
}
