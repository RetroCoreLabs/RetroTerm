//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// NDSSKL, CSI s w (ND-12054-1 section 5.55, page 98), and SEE, CSI s Q and CSI &gt; s Q
/// (section 5.65, pages 106 and 107), on the ND Display Terminal 1200.
/// </summary>
/// <remarks>
/// Until 4 December 2026 neither was decoded on the TDV 1200: CSI n w was counted as unhandled
/// and CSI n Q went to the base class, where it is PPR (Page Position Relative) and moved the
/// screen to another page of memory.
/// </remarks>
public class Tdv1200SoftKeyLevelAndEditingExtentTests
{
    private const char Escape = (char)0x1B;

    private static TDV1200Emulator Tdv1200()
    {
        return new TDV1200Emulator(80, 24, 100);
    }

    private static void Send(TDV1200Emulator emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    private static string Row(TDV1200Emulator emulator, int row, int length)
    {
        var text = new StringBuilder(length);
        for (int col = 0; col < length; col++)
        {
            char c = (char)emulator.Buffer[row, col].Codepoint;
            text.Append(c == '\0' ? ' ' : c);
        }

        return text.ToString();
    }

    [Theory]
    [InlineData("", Tdv1200SoftKeyLevel.Push, false)]      // DEFAULT: 1
    [InlineData("1", Tdv1200SoftKeyLevel.Push, false)]
    [InlineData("2", Tdv1200SoftKeyLevel.Program, false)]
    [InlineData("3", Tdv1200SoftKeyLevel.Terminal, false)]
    [InlineData("4", Tdv1200SoftKeyLevel.Push, true)]
    [InlineData("5", Tdv1200SoftKeyLevel.Program, true)]
    [InlineData("6", Tdv1200SoftKeyLevel.Terminal, true)]
    public void NdsSklSetsTheSoftKeyLevelAndWhetherItsLabelsAreSuppressed(string parameter, Tdv1200SoftKeyLevel level, bool suppressed)
    {
        var emulator = Tdv1200();
        Send(emulator, Escape + "[3w"); // start somewhere other than the expected level

        Send(emulator, Escape + "[" + parameter + "w");

        Assert.Equal(level, emulator.SoftKeyLevel);
        Assert.Equal(suppressed, emulator.SoftKeyLabelsSuppressed);
        Assert.Empty(emulator.UnrecognisedSequences);
    }

    [Fact]
    public void AMeaninglessSoftKeyLevelIsIgnoredAndCounted()
    {
        var emulator = Tdv1200();
        Send(emulator, Escape + "[2w");

        // 5.55: "If the value of s is meaningless, the sequence is ignored, and a parameter error occurs."
        Send(emulator, Escape + "[7w");

        Assert.Equal(Tdv1200SoftKeyLevel.Program, emulator.SoftKeyLevel);
        Assert.True(emulator.UnrecognisedSequences.ContainsKey("NDSSKL 7"));
    }

    [Theory]
    [InlineData("", Tdv1200EditingExtent.Page)]   // DEFAULT: 0
    [InlineData("0", Tdv1200EditingExtent.Page)]
    [InlineData("1", Tdv1200EditingExtent.Line)]
    [InlineData(">0", Tdv1200EditingExtent.WorkAreaLine)]
    [InlineData(">", Tdv1200EditingExtent.WorkAreaLine)]
    public void SeeSetsTheEditingExtent(string parameter, Tdv1200EditingExtent extent)
    {
        var emulator = Tdv1200();
        Send(emulator, Escape + "[1Q");
        if (extent == Tdv1200EditingExtent.Line)
        {
            Send(emulator, Escape + "[0Q");
        }

        Send(emulator, Escape + "[" + parameter + "Q");

        Assert.Equal(extent, emulator.EditingExtent);
        Assert.Equal(1, emulator.CurrentPage); // not PPR
        Assert.Empty(emulator.UnrecognisedSequences);
    }

    [Fact]
    public void AMeaninglessEditingExtentIsIgnoredAndCounted()
    {
        var emulator = Tdv1200();
        Send(emulator, Escape + "[1Q");

        Send(emulator, Escape + "[2Q" + Escape + "[>1Q");

        Assert.Equal(Tdv1200EditingExtent.Line, emulator.EditingExtent);
        Assert.True(emulator.UnrecognisedSequences.ContainsKey("SEE 2"));
        Assert.True(emulator.UnrecognisedSequences.ContainsKey("SEE > 1"));
    }

    [Fact]
    public void InPageExtentIchShiftsTheRestOfThePageAcrossLineEnds()
    {
        var emulator = Tdv1200();
        // 78 characters on row 0, "XY" ending the row; row 1 starts "next".
        Send(emulator, new string('a', 78) + "XYnext");
        Send(emulator, Escape + "[0Q" + Escape + "[1;77H" + Escape + "[2@");

        // 5.65 parameter 0: "The shifted part consists of the entire page." What falls off the
        // end of row 0 continues at the start of row 1.
        Assert.Equal("  ", Row(emulator, 0, 78).Substring(76, 2));
        Assert.Equal((uint)'a', emulator.Buffer[0, 78].Codepoint);
        Assert.Equal((uint)'a', emulator.Buffer[0, 79].Codepoint);
        Assert.Equal("XYnext", Row(emulator, 1, 6));
    }

    [Fact]
    public void InPageExtentDchPullsTheNextLineBack()
    {
        var emulator = Tdv1200();
        Send(emulator, new string('a', 80) + "XYnext");
        Send(emulator, Escape + "[0Q" + Escape + "[1;79H" + Escape + "[2P");

        Assert.Equal("XY", Row(emulator, 0, 80).Substring(78, 2));
        Assert.Equal("next", Row(emulator, 1, 4));
    }

    [Fact]
    public void InLineExtentIchStaysOnTheLine()
    {
        var emulator = Tdv1200();
        Send(emulator, new string('a', 78) + "XYnext");
        Send(emulator, Escape + "[1Q" + Escape + "[1;77H" + Escape + "[2@");

        Assert.Equal("next", Row(emulator, 1, 4));
    }

    [Fact]
    public void InWorkAreaLineExtentNothingShiftsWhenTheCursorIsOutsideTheWorkArea()
    {
        var emulator = Tdv1200();
        Send(emulator, "abcdef");
        emulator.WorkAreas.DefineWorkArea(10, 5, 30, 15);

        // 5.65 '>' 0: "If the cursor is outside the work area, the shift operation is not performed."
        Send(emulator, Escape + "[>0Q" + Escape + "[1;1H" + Escape + "[2@");

        Assert.Equal("abcdef", Row(emulator, 0, 6));
    }

    [Fact]
    public void InWorkAreaLineExtentOnlyThePartInsideTheWorkAreaShifts()
    {
        var emulator = Tdv1200();
        Send(emulator, Escape + "[6;1H" + new string('x', 40));
        emulator.WorkAreas.DefineWorkArea(10, 4, 20, 15); // columns 11 to 19 inside: TDVWorkAreas excludes its boundaries

        Send(emulator, Escape + "[>0Q" + Escape + "[6;12H" + Escape + "[2@");

        Assert.Equal(new string('x', 11) + "  " + new string('x', 27), Row(emulator, 5, 40));
    }
}
