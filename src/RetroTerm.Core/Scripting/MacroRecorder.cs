//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using RetroTerm.Core.Terminal.Input;

namespace RetroTerm.Core.Scripting;

/// <summary>
/// Records what is typed into a terminal as a script that types it again: a macro, in the script
/// language RUN, the script console and terminal_run_script already play (PLAN.md Q5a, Ronny's
/// list of 22 November 2026: "Macros: record and replay keys and text, built on RetroTerm's
/// existing script language so MCP and scripts get them too").
/// </summary>
/// <remarks>
/// <para>
/// The terminal reports each piece of input when it reaches the screen
/// (<see cref="ITypedInputTerminal"/>), and each becomes the command that does the same thing:
/// typed characters one SEND line (merged until something else comes), a named key SENDKEY
/// family.name, the cursor put on a cell CURSOR row column, a paste PASTE text=. After a key that
/// goes to the host the keyboard stays locked until the host answers, so WAITUNLOCK follows it:
/// typing on would be refused, and the recording was made by a person who waited.
/// </para>
/// <para>
/// A character typed into a field the screen does not show (a password field) is NOT written:
/// the script file is plain text in the settings folder. A comment line stands where it was, says
/// how many characters there were, and <see cref="HiddenCharacters"/> counts them, so playing the
/// macro fails at the password visibly rather than leaking it.
/// </para>
/// <para>
/// Input arrives on the session thread; build the script after <see cref="Stop"/>, on that thread
/// too (MACRO does both inside one session-thread job).
/// </para>
/// </remarks>
public sealed class MacroRecorder
{
    private readonly ITypedInputTerminal _terminal;
    private readonly string _family;
    private readonly List<string> _lines = new List<string>();
    private readonly StringBuilder _text = new StringBuilder();
    private int _hiddenRun;
    private bool _recording;

    /// <summary>
    /// Initializes a new instance of the <see cref="MacroRecorder"/> class and starts recording.
    /// </summary>
    /// <param name="terminal">
    /// The terminal to record.
    /// </param>
    /// <param name="family">
    /// The SENDKEY family its keys belong to, such as IBM.
    /// </param>
    public MacroRecorder(ITypedInputTerminal terminal, string family)
    {
        _terminal = terminal ?? throw new ArgumentNullException(nameof(terminal));
        _family = family ?? throw new ArgumentNullException(nameof(family));
        _recording = true;
        _terminal.InputTyped += OnInputTyped;
    }

    /// <summary>
    /// Gets how many characters were typed into fields the screen does not show, and so left out.
    /// </summary>
    public int HiddenCharacters { get; private set; }

    /// <summary>
    /// Gets how many pieces of input were recorded so far: characters, keys, cursor placements and
    /// pastes.
    /// </summary>
    public int InputCount { get; private set; }

    /// <summary>
    /// Stops listening to the terminal. The script stays readable through <see cref="ToScript"/>.
    /// </summary>
    public void Stop()
    {
        if (!_recording)
        {
            return;
        }

        _recording = false;
        _terminal.InputTyped -= OnInputTyped;
    }

    /// <summary>
    /// Builds the script: one command per line, with a heading comment.
    /// </summary>
    /// <param name="heading">
    /// The first comment line, without the #.
    /// </param>
    /// <returns>
    /// The script text, ending in a line break.
    /// </returns>
    public string ToScript(string heading)
    {
        var script = new StringBuilder(256);
        script.Append("# ").Append(heading).Append('\n');
        for (int i = 0; i < _lines.Count; i++)
        {
            script.Append(_lines[i]).Append('\n');
        }

        // What is still open at the end: the typed text, or a run of hidden characters.
        AppendPending(script);
        return script.ToString();
    }

    private void OnInputTyped(TypedInput input)
    {
        InputCount++;
        if (input.Kind == TypedInputKind.Character)
        {
            if (input.Hidden)
            {
                FlushText();
                _hiddenRun++;
                HiddenCharacters++;
            }
            else
            {
                FlushHidden();
                _text.Append(input.Text);
            }

            return;
        }

        FlushText();
        FlushHidden();
        switch (input.Kind)
        {
            case TypedInputKind.Key:
                _lines.Add("SENDKEY " + _family + "." + input.Text);
                break;

            case TypedInputKind.Cursor:
                _lines.Add("CURSOR " + input.Row.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + " " + input.Column.ToString(System.Globalization.CultureInfo.InvariantCulture));
                if (input.PressEnter)
                {
                    _lines.Add("SENDKEY " + _family + ".ENTER");
                }

                break;

            case TypedInputKind.Paste:
                _lines.Add("PASTE text=" + ScriptStringEscapes.ToScriptLiteral(input.Text));
                break;
        }

        if (input.Attention)
        {
            _lines.Add("WAITUNLOCK");
        }
    }

    private void FlushText()
    {
        if (_text.Length == 0)
        {
            return;
        }

        _lines.Add("SEND " + ScriptStringEscapes.ToScriptLiteral(_text.ToString()));
        _text.Clear();
    }

    private void FlushHidden()
    {
        if (_hiddenRun == 0)
        {
            return;
        }

        _lines.Add(HiddenLine(_hiddenRun));
        _hiddenRun = 0;
    }

    private void AppendPending(StringBuilder script)
    {
        if (_text.Length > 0)
        {
            script.Append("SEND ").Append(ScriptStringEscapes.ToScriptLiteral(_text.ToString())).Append('\n');
        }

        if (_hiddenRun > 0)
        {
            script.Append(HiddenLine(_hiddenRun)).Append('\n');
        }
    }

    private static string HiddenLine(int count)
    {
        return "# " + count.ToString(System.Globalization.CultureInfo.InvariantCulture)
            + (count == 1 ? " character" : " characters")
            + " typed into a field the screen does not show (a password) are not kept here";
    }
}
