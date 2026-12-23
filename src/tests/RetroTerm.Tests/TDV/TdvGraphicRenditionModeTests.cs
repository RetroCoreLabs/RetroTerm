//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// GRM, the graphic rendition mode switch - 2215 mode 62, three positions.
/// </summary>
/// <remarks>
/// <para><b>Why this one matters more than the other soft switches</b></para>
/// A real PED initialisation string sends it. The capture behind the mode work of
/// 11 September 2026 reads <c>ESC [ 62;36;66 l</c> - three numbers in one sequence, and 62 is the
/// first of them.
///
/// <para><b>Three positions on the 2215, two on the ND-1200</b></para>
/// TDV 2215 section 8.7.1 gives 62 as RM = ATTR, 1.SM = UNDERLINE, 2.SM = SGR. ND Display Terminal
/// 1200 section 5.64 lists the same number with only ATTRIBUTE and UNDERLINE. The models differ,
/// and the three-position walk is what this program keeps.
///
/// <para><b>The switch is held; the semantics are not implemented</b></para>
/// On a real 2215, ATTR makes SGR do nothing and turns SO Y SI into an invisible attribute cell
/// that occupies a screen position, UNDERLINE turns SO and SI into underline on and off, and
/// changing the switch erases the screen. None of that happens here yet - see the tests at the
/// bottom, which pin what this program does TODAY so that building the real behaviour has to
/// change them deliberately.
/// </remarks>
public class TdvGraphicRenditionModeTests
{
    /// <summary>
    /// The escape character, built from its code so no raw control byte lands in this file.
    /// </summary>
    private const char Escape = (char)0x1B;

    /// <summary>
    /// Feeds a sequence, supplying the escape.
    /// </summary>
    /// <param name="emulator">
    /// The emulator to feed.
    /// </param>
    /// <param name="sequence">
    /// The sequence after the escape.
    /// </param>
    private static void Feed(TDVEmulatorBase emulator, string sequence)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(Escape + sequence));
    }

    /// <summary>
    /// It starts on SGR, which is what this program actually does.
    /// </summary>
    /// <remarks>
    /// The 2215's factory switch listing has GRM on ATTR. This program starts on SGR deliberately:
    /// it honours CSI Ps m and treats SO and SI as character-set shifts, so reporting ATTR would
    /// name a position the terminal does not behave like.
    /// </remarks>
    [Fact]
    public void ItStartsOnSgrBecauseThatIsWhatThisTerminalDoes()
    {
        var emulator = new TDV2200Emulator(80, 24);

        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Sgr, emulator.GraphicRenditionMode);
    }

    /// <summary>
    /// RM goes to ATTR from any position, which is what PED's initialisation sends.
    /// </summary>
    [Fact]
    public void ResetGoesToAttributeFromAnywhere()
    {
        var emulator = new TDV2200Emulator(80, 24);

        Feed(emulator, "[62l");
        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Attribute, emulator.GraphicRenditionMode);

        Feed(emulator, "[62h");
        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Underline, emulator.GraphicRenditionMode);

        Feed(emulator, "[62l");
        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Attribute, emulator.GraphicRenditionMode);
    }

    /// <summary>
    /// Each SM advances one position and SGR is as far as it goes.
    /// </summary>
    /// <remarks>
    /// Section 8.7.1: "for switches with more than two settings, each SM increments the setting
    /// until it reaches its highest value, where it stays until RM".
    /// </remarks>
    [Fact]
    public void EachSetAdvancesOnePositionAndStopsAtSgr()
    {
        var emulator = new TDV2200Emulator(80, 24);
        Feed(emulator, "[62l");

        Feed(emulator, "[62h");
        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Underline, emulator.GraphicRenditionMode);

        Feed(emulator, "[62h");
        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Sgr, emulator.GraphicRenditionMode);

        Feed(emulator, "[62h");
        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Sgr, emulator.GraphicRenditionMode);
    }

    /// <summary>
    /// The switch survives being the first number of a three-number list, which is how PED sends it.
    /// </summary>
    /// <remarks>
    /// <c>ESC [ 62;36;66 l</c> from a real TDV2200 termcap: GRM to ATTR, end-of-line wrap off, and
    /// the 2115 switch on, in one sequence. Every number has to land.
    /// </remarks>
    [Fact]
    public void PedsOwnThreeNumberInitialisationLandsAllThree()
    {
        var emulator = new TDV2200Emulator(80, 24);

        Feed(emulator, "[62;36;66l");

        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Attribute, emulator.GraphicRenditionMode);
        Assert.True(emulator.Is2115CompatibilityMode, "mode 66 was last in the list and was dropped");
    }

    /// <summary>
    /// A terminal reset puts it back to SGR.
    /// </summary>
    [Fact]
    public void ResetToInitialStateReturnsToSgr()
    {
        var emulator = new TDV2200Emulator(80, 24);
        Feed(emulator, "[62l");
        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Attribute, emulator.GraphicRenditionMode);

        emulator.ResetToInitialState();

        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Sgr, emulator.GraphicRenditionMode);
    }

    /// <summary>
    /// The TDV 2200 ignores SGR in the ATTR position.
    /// </summary>
    /// <remarks>
    /// This test used to pin the opposite as a known shortfall. The TDV 2200's own ROM settles it:
    /// csi_m (U93 3B3A) reads Graphic Rendition Mode and ends the sequence unless it is SGR.
    /// </remarks>
    [Fact]
    public void Tdv2200IgnoresSgrInAttributeMode()
    {
        var emulator = new TDV2200Emulator(80, 24);

        Feed(emulator, "[62l");                       // ATTR
        Feed(emulator, "[1m");                        // bold
        emulator.ProcessData(Encoding.ASCII.GetBytes("X"));

        Assert.True((emulator.Buffer.GetCell(0, 0).Attributes & CharacterAttributes.Bold) == 0);
        Assert.Equal('X', (char)emulator.Buffer.GetCell(0, 0).Codepoint);
    }

    /// <summary>
    /// On the TDV 2200, changing the switch erases the screen and homes the cursor.
    /// </summary>
    /// <remarks>
    /// The 2215 erases (section 4.2.3, "When the GRM switch is changed, the screen will be erased",
    /// and its firmware; done 23 December 2026, TdvTextVideoAndGrmEraseRenderTests). Until the same
    /// day this test pinned NO erase on the 2200, because its 9 S firmware findings recorded none.
    /// Measured on the real 9 S firmware since (docs\spec\TDV1200\ROM\measured-open-cases-2026-12-23.txt,
    /// case 4, state B): HELLO then CSI 62 l leaves no row with ink and the cursor at row 1 col 1.
    /// Tdv2200OpenCasesFollowTheFirmwareTests repeats that case byte for byte.
    /// </remarks>
    [Fact]
    public void ChangingTheSwitchErasesTheScreenAndHomesTheCursor()
    {
        var emulator = new TDV2200Emulator(80, 24);
        emulator.ProcessData(Encoding.ASCII.GetBytes("HELLO"));

        Feed(emulator, "[62l");

        Assert.Equal(0u, emulator.Buffer.GetCell(0, 0).Codepoint);
        Assert.Equal((0, 0), (emulator.Cursor.Row, emulator.Cursor.Column));
    }
}
