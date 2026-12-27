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
/// Characters typed into a field the screen does not show (a password field) become one
/// SENDSECRET line, kept as the stop chooses (<see cref="SecretStorage"/>, Ronny's rule of
/// 27 December 2026): Windows Data Protection on Windows; elsewhere XOR 127 and base64 only when
/// the user has allowed it, or else no password at all and a line that asks for it when the
/// script runs. The plain password is held in memory only until the script is built.
/// <see cref="HiddenCharacters"/> counts them, so the stop knows whether to ask.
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
    private readonly List<string?> _lines = new List<string?>();
    private readonly StringBuilder _text = new StringBuilder();
    private readonly StringBuilder _hidden = new StringBuilder();

    // The passwords, in order; a null in _lines stands where each one goes.
    private readonly List<string> _secrets = new List<string>();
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
    /// <param name="storage">
    /// How each password is kept.
    /// </param>
    /// <returns>
    /// The script text, ending in a line break.
    /// </returns>
    public string ToScript(string heading, SecretStorage storage)
    {
        var script = new StringBuilder(256);
        script.Append("# ").Append(heading).Append('\n');
        // What is still open at the end, the typed text or a run of hidden characters, is a
        // line like the rest; flushing is harmless after Stop, as no input comes any more.
        FlushText();
        FlushHidden();
        int secret = 0;
        for (int i = 0; i < _lines.Count; i++)
        {
            string? line = _lines[i];
            if (line == null)
            {
                line = SecretLine(_secrets[secret], ++secret, storage);
            }

            script.Append(line).Append('\n');
        }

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
                _hidden.Append(input.Text);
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
        if (_hidden.Length == 0)
        {
            return;
        }

        _lines.Add(null);
        _secrets.Add(_hidden.ToString());
        _hidden.Clear();
    }

    private static string SecretLine(string secret, int number, SecretStorage storage)
    {
        switch (storage)
        {
            case SecretStorage.Windows:
                return "SENDSECRET windows=" + ScriptStringEscapes.ToScriptLiteral(ScriptSecret.ProtectForWindows(secret));

            case SecretStorage.Xor127:
                return "# The password below is kept the unsafe way, XOR 127 and base64: anyone with this file can read it\n"
                    + "SENDSECRET xor127=" + ScriptStringEscapes.ToScriptLiteral(ScriptSecret.ProtectWithXor127(secret));

            default:
                return "SENDSECRET ask=" + ScriptStringEscapes.ToScriptLiteral("Password "
                    + number.ToString(System.Globalization.CultureInfo.InvariantCulture) + " of this script ("
                    + secret.Length.ToString(System.Globalization.CultureInfo.InvariantCulture)
                    + (secret.Length == 1 ? " character" : " characters") + " were typed when it was recorded)");
        }
    }

}
