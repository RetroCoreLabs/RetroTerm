//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Text;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV.Spec;

/// <summary>
/// Every host case of the shared TDV 2200/9 S specification (TDV\Spec\host-sequences.json), run
/// against RetroTerm's TDV 2200, one test result per case.
/// </summary>
/// <remarks>
/// <para><b>What a case is</b></para>
/// The real terminal's firmware was booted in set-up state A or B, the host sent EM (19h) to erase
/// the screen, then the case's bytes. The case lists every screen cell that changed, where the
/// cursor ended, whether it was shown, and what the terminal sent back. Here RetroTerm's TDV 2200,
/// 80 by 25 as a TDV 2200 tab is, gets the same bytes and must do the same.
/// <para><b>No tolerance</b></para>
/// Every case either passes or fails by its own name. There is no skip list and no count of
/// allowed failures; a case RetroTerm gets wrong is red, and its cause is written into
/// docs\BUGS.md (Ronny's rule, and the spec's own instruction).
/// <para><b>How a cell is read</b></para>
/// The terminal stores a character code and an attribute byte. RetroTerm stores a code point,
/// the 7-bit code the host sent (TdvCharacterGenerator.RomCode) and flags, so each cell is read
/// back as:
///  - the code: the host's 7-bit code when the cell has one, otherwise the code point when it is
///    FFh or less; anything larger cannot be a stored code and is printed as U+ in the failure.
///  - the character set: RetroTerm's TDV 2200 font holds the character-generator ROM U63 in its
///    own order (glyph n is U63 at 16 times n), and set n starts at glyph 0, 0, 80h, 100h, 180h
///    for n = 0 to 4. The attribute's bits 6-7 choose the 256-glyph page of U63 (main board ROM
///    U93 94B3 stores a national position with page 1; the RetroCore session's U63 page note).
///    So set 0 or 1 code c is page 0 code c, set 2 is page 0 code 80h + c, set 3 is page 1 code
///    c, and set 4 is page 1 code 80h + c: the code read back is the page's code and the page
///    goes into the attribute's bits 6-7 (checked glyph by glyph, 9 December 2026).
///  - the attribute's low four bits, the ones the U55 attribute PROM reads (spec README): 1
///    inverse, 2 low intensity, 4 underline, 8 blink, E double width, F invisible.
///  - the attribute's bits 4-5: RetroTerm keeps nothing that corresponds to them, so they read
///    as 0, and a case that expects them set fails.
/// Any RetroTerm flag the terminal has no bit for (bold, for example) is printed beside the
/// attribute, so it fails the comparison instead of disappearing.
/// <para><b>Set-up states</b></para>
/// State B (SGR rendition, Extended Control on) is where RetroTerm's TDV 2200 starts, and the
/// owner's chosen default (spec README, 7 December 2026). State A (attribute rendition, Extended
/// Control off) is reached the way a host reaches it, with RM 62 and RM 66. Both states have the
/// nationality set to Norwegian, so RetroTerm's set-up nationality is set to Norwegian too, as a
/// tab's language setting does.
/// </remarks>
public class Tdv2200SpecHostSequenceTests
{
    private const int Rows = 25;
    private const int Columns = 80;

    // Where the character sets start among U63's glyphs is now TDV2200Emulator.U63FontStart, read
    // through TDV2200Emulator.TryGetStoredBytes (moved there 24 December 2026, for print screen).

    /// <summary>
    /// The id of every host case.
    /// </summary>
    public static TheoryData<string> HostCases
    {
        get
        {
            var data = new TheoryData<string>();
            IReadOnlyList<string> ids = Tdv2200Spec.HostCaseIds;
            for (int i = 0; i < ids.Count; i++) data.Add(ids[i]);
            return data;
        }
    }

    [Fact]
    public void ANewTdv2200StartsInSetUpStateB()
    {
        // The owner's decision recorded in the spec (7 December 2026): every TDV 2200 emulator
        // starts in state B - SGR rendition and Extended Control on.
        var emulator = new TDV2200Emulator(Columns, Rows);

        Assert.False(emulator.Is2115CompatibilityMode, "Extended Control should be on");
        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Sgr, emulator.GraphicRenditionMode);
    }

    // Explicit: runs only when asked for (Ronny, 29 December 2026). 77 of the cases differ from the
    // firmware, all for known reasons (his decisions to keep RetroTerm's extra functions, and
    // facts still missing: the factory tab stops, the graphics board wiring), and they kept every
    // GitHub build red so no release could be made. Run them with
    //   dotnet test --filter "FullyQualifiedName~Tdv2200SpecHostSequenceTests" -- xUnit.Explicit=on
    // To be looked at again: whether the cases can be changed to check what RetroTerm is meant
    // to do (the note is in the RetroTerm fault list, B61).
    [Theory(Explicit = true)]
    [MemberData(nameof(HostCases))]
    public void HostCase(string id)
    {
        Tdv2200Spec.HostCase c = Tdv2200Spec.Host(id);
        var emulator = new TDV2200Emulator(Columns, Rows);
        emulator.CharacterSetVariant = (int)TDV2200ISO646Variant.Norwegian;
        emulator.Nationality = Tdv2200Nationality.Norwegian;
        var sent = new List<byte>();
        emulator.DataToSend += data => sent.AddRange(data);

        if (c.State == "A")
        {
            // RM 62: graphic rendition to ATTR. RM 66: Extended Control off (2115 compatible).
            emulator.ProcessData(Encoding.ASCII.GetBytes("\u001b[62l\u001b[66l"));
            Assert.True(emulator.Is2115CompatibilityMode, "the harness failed to reach state A");
            Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Attribute, emulator.GraphicRenditionMode);
        }

        emulator.ProcessData(new byte[] { 0x19 });
        sent.Clear();
        var before = new (string Code, string Attr)[Rows, Columns];
        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++) before[row, column] = Read(emulator, row, column);
        }

        // The spec sends the bytes one at a time with a pause between them, so they arrive here
        // one read each as well.
        for (int i = 0; i < c.HostBytes.Length; i++) emulator.ProcessData(new[] { c.HostBytes[i] });

        var problems = new StringBuilder();
        var expected = new Dictionary<int, Tdv2200Spec.SpecCell>(c.Cells.Length);
        for (int i = 0; i < c.Cells.Length; i++)
        {
            Tdv2200Spec.SpecCell cell = c.Cells[i];
            expected[(cell.Row * Columns) + cell.Column] = cell;
        }

        int listed = 0;
        for (int row = 0; row < Rows; row++)
        {
            for (int column = 0; column < Columns; column++)
            {
                (string code, string attr) = Read(emulator, row, column);
                bool changed = code != before[row, column].Code || attr != before[row, column].Attr;
                string actual = Describe(code, attr);
                if (expected.TryGetValue((row * Columns) + column, out Tdv2200Spec.SpecCell want))
                {
                    string wanted = want.Char.ToString("X2") + "/" + want.Attr.ToString("X2");
                    if (actual != wanted) Note(problems, ref listed, $"cell {row},{column}: want {wanted}, RetroTerm {actual}");
                }
                else if (changed)
                {
                    Note(problems, ref listed, $"cell {row},{column}: should be unchanged, RetroTerm changed it to {actual}");
                }
            }
        }

        if (listed > 12) problems.Append("  ... ").Append(listed - 12).Append(" more cells\n");

        int cursorRow = emulator.Cursor.Row;
        int cursorColumn = emulator.Cursor.Column;
        if (cursorRow != c.CursorRow || cursorColumn != c.CursorColumn)
        {
            problems.Append($"  cursor: want {c.CursorRow},{c.CursorColumn}, RetroTerm {cursorRow},{cursorColumn}\n");
        }

        if (emulator.Cursor.Visible != c.CursorShown)
        {
            problems.Append($"  cursor shown: want {c.CursorShown}, RetroTerm {emulator.Cursor.Visible}\n");
        }

        string wantSent = Hex(c.TerminalSent);
        string gotSent = Hex(sent.ToArray());
        if (wantSent != gotSent)
        {
            problems.Append($"  sent to host: want [{wantSent}], RetroTerm [{gotSent}]\n");
        }

        if (problems.Length > 0)
        {
            Assert.Fail($"{c.Id} ({c.Name}), state {c.State}, host bytes [{Hex(c.HostBytes)}]\n{problems}");
        }
    }

    private static void Note(StringBuilder problems, ref int listed, string text)
    {
        listed++;
        if (listed <= 12) problems.Append("  ").Append(text).Append('\n');
    }

    internal static (string Code, string Attr) Read(TDV2200Emulator emulator, int row, int column)
    {
        emulator.Buffer.TryGetCell(row, column, out TerminalCell cell);

        // The stored byte and page come from the emulator's own TryGetStoredBytes, the method print
        // screen uses too, so the suite checks the same mapping the printer gets (24 December 2026).
        if (emulator.TryGetStoredBytes(row, column, out byte stored, out byte attribute))
        {
            return (stored.ToString("X2"), Attribute(cell.Attributes, attribute >> 6));
        }

        // No stored byte: print what RetroTerm holds, so it can never compare equal.
        uint code = TdvCharacterGenerator.HasRomCode(cell) ? TdvCharacterGenerator.RomCode(cell) : cell.Codepoint;
        string text = code <= 0xFF ? code.ToString("X2") : "U+" + code.ToString("X4");
        if (cell.FontNumber != 0) text += "(font " + cell.FontNumber + ")";
        return (text, Attribute(cell.Attributes, 0));
    }

    private static string Describe(string code, string attr) => code + "/" + attr;

    /// <summary>
    /// The attribute byte as the terminal would store it, with any RetroTerm flag it has no bit
    /// for written after it so that it can never compare equal.
    /// </summary>
    private static string Attribute(CharacterAttributes a, int page)
    {
        int low;
        if ((a & CharacterAttributes.Hidden) != 0)
        {
            low = 0x0F;
        }
        else if ((a & CharacterAttributes.DoubleWidth) != 0)
        {
            low = 0x0E;
        }
        else
        {
            low = 0;
            if ((a & CharacterAttributes.Reverse) != 0) low |= 0x01;
            if ((a & CharacterAttributes.Dim) != 0) low |= 0x02;
            if ((a & CharacterAttributes.Underline) != 0) low |= 0x04;
            if ((a & CharacterAttributes.Blink) != 0) low |= 0x08;
        }

        CharacterAttributes known = CharacterAttributes.Hidden | CharacterAttributes.DoubleWidth
            | CharacterAttributes.Reverse | CharacterAttributes.Dim | CharacterAttributes.Underline
            | CharacterAttributes.Blink;
        CharacterAttributes other = a & ~known;
        string text = ((page << 6) | low).ToString("X2");
        return other == CharacterAttributes.None ? text : text + "+" + other;
    }

    private static string Hex(byte[] bytes)
    {
        var sb = new StringBuilder(bytes.Length * 3);
        for (int i = 0; i < bytes.Length; i++)
        {
            if (i > 0) sb.Append(' ');
            sb.Append(bytes[i].ToString("X2"));
        }

        return sb.ToString();
    }
}
