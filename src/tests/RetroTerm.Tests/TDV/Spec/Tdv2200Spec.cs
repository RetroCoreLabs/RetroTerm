//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace RetroTerm.Tests.TDV.Spec;

/// <summary>
/// Reads the shared TDV 2200/9 S specification files that sit beside this class (TDV\Spec).
/// </summary>
/// <remarks>
/// The files are measured, not written by hand: RetroCore runs the terminal's real firmware and
/// records what it does (README.md in this folder). They are copied here unchanged; a missing
/// file fails every test that needs it, it never skips them.
/// </remarks>
internal static class Tdv2200Spec
{
    private static readonly object s_lock = new();
    private static Dictionary<string, HostCase>? s_hostCases;
    private static List<string>? s_hostCaseIds;

    /// <summary>
    /// The id of every host case, in the file's order.
    /// </summary>
    public static IReadOnlyList<string> HostCaseIds
    {
        get
        {
            LoadHostCases();
            return s_hostCaseIds!;
        }
    }

    /// <summary>
    /// One host case by its id.
    /// </summary>
    /// <param name="id">
    /// The case's id, for example A-c0-top-00.
    /// </param>
    /// <returns>
    /// The case.
    /// </returns>
    public static HostCase Host(string id)
    {
        LoadHostCases();
        return s_hostCases![id];
    }

    /// <summary>
    /// Turns the spec's byte notation, two-digit hex numbers separated by spaces, into bytes.
    /// </summary>
    /// <param name="text">
    /// For example "1B 5B 31 36 5F"; an empty string is no bytes.
    /// </param>
    /// <returns>
    /// The bytes.
    /// </returns>
    public static byte[] ParseBytes(string text)
    {
        if (text.Length == 0) return Array.Empty<byte>();
        string[] parts = text.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        byte[] bytes = new byte[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            bytes[i] = byte.Parse(parts[i], NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        return bytes;
    }

    private static string PathOf(string file)
        => Path.Combine(AppContext.BaseDirectory, "TDV", "Spec", file);

    private static void LoadHostCases()
    {
        lock (s_lock)
        {
            if (s_hostCases != null) return;

            string path = PathOf("host-sequences.json");
            if (!File.Exists(path))
            {
                throw new FileNotFoundException(
                    "The TDV 2200 spec file is missing from the test output: " + path, path);
            }

            using JsonDocument doc = JsonDocument.Parse(File.ReadAllBytes(path));
            JsonElement cases = doc.RootElement.GetProperty("cases");
            var byId = new Dictionary<string, HostCase>(cases.GetArrayLength(), StringComparer.Ordinal);
            var ids = new List<string>(cases.GetArrayLength());
            for (int i = 0; i < cases.GetArrayLength(); i++)
            {
                JsonElement c = cases[i];
                JsonElement expected = c.GetProperty("expected");
                JsonElement cellsJson = expected.GetProperty("cells");
                var cells = new SpecCell[cellsJson.GetArrayLength()];
                for (int j = 0; j < cells.Length; j++)
                {
                    JsonElement cell = cellsJson[j];
                    cells[j] = new SpecCell(
                        cell.GetProperty("row").GetInt32(),
                        cell.GetProperty("col").GetInt32(),
                        byte.Parse(cell.GetProperty("char").GetString()!, NumberStyles.HexNumber, CultureInfo.InvariantCulture),
                        byte.Parse(cell.GetProperty("attr").GetString()!, NumberStyles.HexNumber, CultureInfo.InvariantCulture));
                }

                JsonElement cursor = expected.GetProperty("cursor");
                var hostCase = new HostCase(
                    c.GetProperty("id").GetString()!,
                    c.GetProperty("state").GetString()!,
                    c.GetProperty("group").GetString()!,
                    c.GetProperty("name").GetString()!,
                    ParseBytes(c.GetProperty("hostBytes").GetString()!),
                    cells,
                    cursor.GetProperty("row").GetInt32(),
                    cursor.GetProperty("col").GetInt32(),
                    cursor.GetProperty("shown").GetBoolean(),
                    ParseBytes(expected.GetProperty("terminalSent").GetString()!));
                byId.Add(hostCase.Id, hostCase);
                ids.Add(hostCase.Id);
            }

            s_hostCaseIds = ids;
            s_hostCases = byId;
        }
    }

    /// <summary>
    /// One screen cell as the terminal stores it: the character code and the attribute byte.
    /// </summary>
    /// <param name="Row">
    /// 0 to 24 from the top.
    /// </param>
    /// <param name="Column">
    /// 0 to 79 from the left.
    /// </param>
    /// <param name="Char">
    /// The character code.
    /// </param>
    /// <param name="Attr">
    /// The attribute byte.
    /// </param>
    internal readonly record struct SpecCell(int Row, int Column, byte Char, byte Attr);

    /// <summary>
    /// One case of bytes from the host and what the real terminal did with them.
    /// </summary>
    /// <param name="Id">
    /// The case's id.
    /// </param>
    /// <param name="State">
    /// The set-up state, A or B.
    /// </param>
    /// <param name="Group">
    /// The kind of case, for example c0, esc, csi.
    /// </param>
    /// <param name="Name">
    /// A readable description of the bytes.
    /// </param>
    /// <param name="HostBytes">
    /// The bytes the host sends.
    /// </param>
    /// <param name="Cells">
    /// Every cell that changed.
    /// </param>
    /// <param name="CursorRow">
    /// Where the cursor ends, row.
    /// </param>
    /// <param name="CursorColumn">
    /// Where the cursor ends, column.
    /// </param>
    /// <param name="CursorShown">
    /// Whether the cursor is shown at the end.
    /// </param>
    /// <param name="TerminalSent">
    /// The bytes the terminal sent back to the host.
    /// </param>
    internal sealed record HostCase(
        string Id,
        string State,
        string Group,
        string Name,
        byte[] HostBytes,
        SpecCell[] Cells,
        int CursorRow,
        int CursorColumn,
        bool CursorShown,
        byte[] TerminalSent);
}
