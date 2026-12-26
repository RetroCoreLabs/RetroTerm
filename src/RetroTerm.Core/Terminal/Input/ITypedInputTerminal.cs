//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Input
{
    /// <summary>
    /// What one piece of typed input was, as a terminal reports it to a macro recorder.
    /// </summary>
    public enum TypedInputKind
    {
        /// <summary>
        /// One character typed at the cursor.
        /// </summary>
        Character,

        /// <summary>
        /// A named key of the terminal (Tab, PF3, Enter), by its name without the family.
        /// </summary>
        Key,

        /// <summary>
        /// The cursor put on a cell by the mouse or a shortcut, and Enter pressed after it when
        /// <see cref="TypedInput.PressEnter"/> says so.
        /// </summary>
        Cursor,

        /// <summary>
        /// Text pasted into the fields.
        /// </summary>
        Paste,
    }

    /// <summary>
    /// One piece of typed input: a character, a key, a cursor placement or a paste.
    /// </summary>
    public readonly struct TypedInput
    {
        private TypedInput(TypedInputKind kind, string text, bool hidden, bool attention, int row, int column, bool pressEnter)
        {
            Kind = kind;
            Text = text;
            Hidden = hidden;
            Attention = attention;
            Row = row;
            Column = column;
            PressEnter = pressEnter;
        }

        /// <summary>
        /// Gets what this input is.
        /// </summary>
        public TypedInputKind Kind { get; }

        /// <summary>
        /// Gets the character, the key name (upper case, without the family) or the pasted text.
        /// Empty for a cursor placement.
        /// </summary>
        public string Text { get; }

        /// <summary>
        /// Gets whether the character went into a field the screen does not show (the 3270's
        /// non-display field, where a host asks for a password).
        /// </summary>
        public bool Hidden { get; }

        /// <summary>
        /// Gets whether the key goes to the host (an attention key), after which the host locks the
        /// keyboard until it answers.
        /// </summary>
        public bool Attention { get; }

        /// <summary>
        /// Gets the cursor's row for a placement, counted from 1 as the CURSOR command counts.
        /// </summary>
        public int Row { get; }

        /// <summary>
        /// Gets the cursor's column for a placement, counted from 1.
        /// </summary>
        public int Column { get; }

        /// <summary>
        /// Gets whether Enter was pressed after the cursor was placed (a 3270 double click, the
        /// ISPF action-bar shortcut).
        /// </summary>
        public bool PressEnter { get; }

        /// <summary>
        /// A typed character.
        /// </summary>
        /// <param name="c">
        /// The character.
        /// </param>
        /// <param name="hidden">
        /// Whether it went into a field the screen does not show.
        /// </param>
        /// <returns>
        /// The input.
        /// </returns>
        public static TypedInput Character(char c, bool hidden) => new TypedInput(TypedInputKind.Character, c.ToString(), hidden, false, 0, 0, false);

        /// <summary>
        /// A named key.
        /// </summary>
        /// <param name="name">
        /// The key's name, without the family.
        /// </param>
        /// <param name="attention">
        /// Whether the key goes to the host.
        /// </param>
        /// <returns>
        /// The input.
        /// </returns>
        public static TypedInput Key(string name, bool attention) => new TypedInput(TypedInputKind.Key, name ?? throw new ArgumentNullException(nameof(name)), false, attention, 0, 0, false);

        /// <summary>
        /// The cursor put on a cell.
        /// </summary>
        /// <param name="row">
        /// The row, from 1.
        /// </param>
        /// <param name="column">
        /// The column, from 1.
        /// </param>
        /// <param name="pressEnter">
        /// Whether Enter was pressed after it.
        /// </param>
        /// <returns>
        /// The input.
        /// </returns>
        public static TypedInput Cursor(int row, int column, bool pressEnter) => new TypedInput(TypedInputKind.Cursor, string.Empty, false, pressEnter, row, column, pressEnter);

        /// <summary>
        /// Text pasted into the fields.
        /// </summary>
        /// <param name="text">
        /// The text, line breaks included.
        /// </param>
        /// <returns>
        /// The input.
        /// </returns>
        public static TypedInput Paste(string text) => new TypedInput(TypedInputKind.Paste, text ?? throw new ArgumentNullException(nameof(text)), false, false, 0, 0, false);
    }

    /// <summary>
    /// A terminal that reports each piece of input at the moment it reaches its screen, so a macro
    /// can be recorded from it (PLAN.md Q5a, 26 December 2026).
    /// </summary>
    /// <remarks>
    /// Raised on the session thread, where the input changes the screen: a key kept while the
    /// keyboard waits on the host is reported when it is typed, not when it was pressed, so the
    /// order is the order the screen saw. Today only the IBM 3270 has it; its keys are named as
    /// SENDKEY IBM.name presses them.
    /// </remarks>
    public interface ITypedInputTerminal
    {
        /// <summary>
        /// Raised on the session thread for each piece of input the screen takes.
        /// </summary>
        event Action<TypedInput>? InputTyped;
    }
}
