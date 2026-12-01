//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Globalization;
using System.Text;

namespace RetroTerm.Core.Scripting;

/// <summary>
/// The string functions and the whole-number plus and minus a SET line can compute:
/// <c>SET name FUNCTION arg ...</c> and <c>SET name a + b</c> / <c>SET name a - b</c>.
/// </summary>
/// <remarks>
/// <para>
/// One table, read by the parser (is the name known, is the number of arguments right) and by
/// the runner (compute the value). A name that is not in the table is refused at parse time by
/// name, with the list. Added 1 December 2026 (PLAN.md item 21; the function list follows
/// docs\SCRIPTING-LANGUAGE-OPTIONS.md section 3.1, which named LEFT, SUBSTR, POS, UPPER, LENGTH
/// and WORD).
/// </para>
/// <para>
/// Positions are counted from 1, as SINTRAN, REXX and the FIELDS/READFIELD commands count. A
/// value that cannot be computed (a word that is not a whole number, a position before 1) fails
/// the script at that line with the reason. Nothing is guessed: there is no "0 when not a number".
/// </para>
/// </remarks>
public static class ScriptFunctions
{
    /// <summary>
    /// One function: its name, how many arguments it takes, and what it does in plain words.
    /// </summary>
    public sealed class Function
    {
        /// <summary>
        /// The name as written in a script (any case).
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// How many arguments follow the name.
        /// </summary>
        public int ArgumentCount { get; }

        /// <summary>
        /// What it does, with an example, for HELP and the parse error.
        /// </summary>
        public string Help { get; }

        /// <summary>
        /// Makes one table entry.
        /// </summary>
        /// <param name="name">
        /// The name.
        /// </param>
        /// <param name="argumentCount">
        /// How many arguments it takes.
        /// </param>
        /// <param name="help">
        /// What it does.
        /// </param>
        public Function(string name, int argumentCount, string help)
        {
            Name = name;
            ArgumentCount = argumentCount;
            Help = help;
        }
    }

    /// <summary>
    /// Every function a SET line can call.
    /// </summary>
    public static readonly Function[] Functions = new[]
    {
        new Function("LENGTH", 1, "LENGTH text - how many characters: SET n LENGTH $line"),
        new Function("UPPER", 1, "UPPER text - in capitals: SET u UPPER $name"),
        new Function("LOWER", 1, "LOWER text - in small letters: SET l LOWER $name"),
        new Function("TRIM", 1, "TRIM text - without blanks at the start and the end: SET t TRIM $field"),
        new Function("LEFT", 2, "LEFT text n - the first n characters (all of it when shorter): SET d LEFT $line 8"),
        new Function("SUBSTR", 3, "SUBSTR text start n - n characters from position start, counted from 1 (fewer at the end): SET d SUBSTR $line 3 5"),
        new Function("POS", 2, "POS text find - where find first starts in text, counted from 1; 0 when it is not there: SET p POS $line \"READY\""),
        new Function("WORD", 2, "WORD text n - the n-th word, counted from 1, words split on blanks; empty when there are fewer: SET w WORD $line 2"),
        new Function("REPLACE", 3, "REPLACE text old new - every old replaced by new: SET r REPLACE $line \".\" \"-\"")
    };

    /// <summary>
    /// The function with this name (any case), or null.
    /// </summary>
    /// <param name="name">
    /// The name as written.
    /// </param>
    /// <returns>
    /// The table entry, or null when there is none.
    /// </returns>
    public static Function? Find(string name)
    {
        for (int i = 0; i < Functions.Length; i++)
        {
            if (string.Equals(Functions[i].Name, name, StringComparison.OrdinalIgnoreCase))
            {
                return Functions[i];
            }
        }
        return null;
    }

    /// <summary>
    /// Every function name, comma separated, for messages.
    /// </summary>
    /// <returns>
    /// The names.
    /// </returns>
    public static string Names()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < Functions.Length; i++)
        {
            if (i > 0)
            {
                sb.Append(", ");
            }
            sb.Append(Functions[i].Name);
        }
        return sb.ToString();
    }

    /// <summary>
    /// True when the word is the plus or the minus of <c>SET name a + b</c>.
    /// </summary>
    /// <param name="word">
    /// The word.
    /// </param>
    /// <returns>
    /// True for + and -.
    /// </returns>
    public static bool IsArithmetic(string word) => word == "+" || word == "-";

    /// <summary>
    /// Reads a whole number the way a script writes one: optional minus sign, digits, nothing else.
    /// </summary>
    /// <param name="text">
    /// The text, already variable-expanded.
    /// </param>
    /// <param name="value">
    /// The number.
    /// </param>
    /// <returns>
    /// True when the text is a whole number.
    /// </returns>
    public static bool TryParseWholeNumber(string text, out long value)
    {
        return long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value);
    }

    /// <summary>
    /// Computes one SET expression: a function call or a plus or minus.
    /// </summary>
    /// <param name="function">
    /// The function name, or "+" or "-".
    /// </param>
    /// <param name="operands">
    /// The arguments, already variable-expanded.
    /// </param>
    /// <param name="result">
    /// The value.
    /// </param>
    /// <param name="error">
    /// Why it could not be computed.
    /// </param>
    /// <returns>
    /// True when a value was computed.
    /// </returns>
    public static bool TryEvaluate(string function, string[] operands, out string result, out string? error)
    {
        result = string.Empty;
        error = null;

        if (IsArithmetic(function))
        {
            if (!TryParseWholeNumber(operands[0], out long left))
            {
                error = $"'{operands[0]}' is not a whole number, so it cannot be used with {function}";
                return false;
            }
            if (!TryParseWholeNumber(operands[1], out long right))
            {
                error = $"'{operands[1]}' is not a whole number, so it cannot be used with {function}";
                return false;
            }
            try
            {
                long value = function == "+" ? checked(left + right) : checked(left - right);
                result = value.ToString(CultureInfo.InvariantCulture);
                return true;
            }
            catch (OverflowException)
            {
                error = $"{operands[0]} {function} {operands[1]} is too large for a whole number";
                return false;
            }
        }

        string text = operands[0];
        switch (function.ToUpperInvariant())
        {
            case "LENGTH":
                result = text.Length.ToString(CultureInfo.InvariantCulture);
                return true;
            case "UPPER":
                result = text.ToUpperInvariant();
                return true;
            case "LOWER":
                result = text.ToLowerInvariant();
                return true;
            case "TRIM":
                result = text.Trim();
                return true;
            case "LEFT":
            {
                if (!TryCount(operands[1], "LEFT", "n", 0, out int n, out error))
                {
                    return false;
                }
                result = n >= text.Length ? text : text.Substring(0, n);
                return true;
            }
            case "SUBSTR":
            {
                if (!TryCount(operands[1], "SUBSTR", "start", 1, out int start, out error)
                    || !TryCount(operands[2], "SUBSTR", "n", 0, out int n, out error))
                {
                    return false;
                }
                int from = start - 1;
                if (from >= text.Length)
                {
                    result = string.Empty;
                    return true;
                }
                result = text.Substring(from, Math.Min(n, text.Length - from));
                return true;
            }
            case "POS":
            {
                if (operands[1].Length == 0)
                {
                    error = "POS needs something to find - the second value is empty";
                    return false;
                }
                result = (text.IndexOf(operands[1], StringComparison.Ordinal) + 1).ToString(CultureInfo.InvariantCulture);
                return true;
            }
            case "WORD":
            {
                if (!TryCount(operands[1], "WORD", "n", 1, out int n, out error))
                {
                    return false;
                }
                result = NthWord(text, n);
                return true;
            }
            case "REPLACE":
            {
                if (operands[1].Length == 0)
                {
                    error = "REPLACE needs something to replace - the second value is empty";
                    return false;
                }
                result = text.Replace(operands[1], operands[2], StringComparison.Ordinal);
                return true;
            }
            default:
                // The parser refuses an unknown name, so this is reached only by a caller that
                // skipped the parser. Say so instead of returning a made-up value.
                error = $"'{function}' is not a function - the functions are {Names()}";
                return false;
        }
    }

    /// <summary>
    /// Reads a count or a position argument and checks its lowest allowed value.
    /// </summary>
    private static bool TryCount(string text, string function, string what, int lowest, out int value, out string? error)
    {
        error = null;
        value = 0;
        if (!int.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out value))
        {
            error = $"{function}: {what} '{text}' is not a whole number";
            return false;
        }
        if (value < lowest)
        {
            error = $"{function}: {what} is {value}, it must be {lowest} or more";
            return false;
        }
        return true;
    }

    /// <summary>
    /// The n-th blank-separated word (from 1), or empty when the text has fewer words.
    /// </summary>
    private static string NthWord(string text, int n)
    {
        int count = 0;
        int i = 0;
        while (i < text.Length)
        {
            while (i < text.Length && char.IsWhiteSpace(text[i]))
            {
                i++;
            }
            if (i >= text.Length)
            {
                break;
            }
            int start = i;
            while (i < text.Length && !char.IsWhiteSpace(text[i]))
            {
                i++;
            }
            count++;
            if (count == n)
            {
                return text.Substring(start, i - start);
            }
        }
        return string.Empty;
    }
}
