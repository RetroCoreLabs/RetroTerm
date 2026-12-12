//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// The TDV 2215's Graphic Rendition Mode switch (GRM, mode 62) decides whether SGR, CSI Ps m, is
/// obeyed at all.
/// </summary>
/// <remarks>
/// TDV 2215 Functional Specifications section 4.2.3: "In the ATTR. state the terminal will not
/// react to the SGR code." Section 8.7, SGR: "This code has effect only if the GRM switch (4.2.3) is
/// set to SGR." Section 8.7.1: mode 62, RM ATTR, 1.SM UNDERLINE, 2.SM SGR. The TDV 1200 and TDV
/// 2200 manuals do not state this rule (BUGS.md B50), so they keep obeying SGR.
/// </remarks>
public class GraphicRenditionModeSgrTests
{
    private const char Escape = (char)0x1B;

    private static void Send(TerminalEmulatorBase emulator, string text)
    {
        emulator.ProcessData(Encoding.ASCII.GetBytes(text));
    }

    private static CharacterAttributes AttributesOfFirstCell(TerminalEmulatorBase emulator)
    {
        return emulator.Buffer.GetCell(0, 0).Attributes;
    }

    [Fact]
    public void Tdv2215InAttrIgnoresSgr()
    {
        var emulator = EmulatorFactory.CreateEmulator("TDV2215", 80, 25, 100);

        Send(emulator, Escape + "[62l" + Escape + "[7mX");

        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Attribute, ((TDVEmulatorBase)emulator).GraphicRenditionMode);
        Assert.Equal(CharacterAttributes.None, AttributesOfFirstCell(emulator) & CharacterAttributes.Reverse);
    }

    [Fact]
    public void Tdv2215InUnderlineIgnoresSgr()
    {
        var emulator = EmulatorFactory.CreateEmulator("TDV2215", 80, 25, 100);

        Send(emulator, Escape + "[62l" + Escape + "[62h" + Escape + "[7mX");

        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Underline, ((TDVEmulatorBase)emulator).GraphicRenditionMode);
        Assert.Equal(CharacterAttributes.None, AttributesOfFirstCell(emulator) & CharacterAttributes.Reverse);
    }

    [Fact]
    public void Tdv2215InSgrObeysSgr()
    {
        var emulator = EmulatorFactory.CreateEmulator("TDV2215", 80, 25, 100);

        Send(emulator, Escape + "[62l" + Escape + "[62;62h" + Escape + "[7mX");

        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Sgr, ((TDVEmulatorBase)emulator).GraphicRenditionMode);
        Assert.Equal(CharacterAttributes.Reverse, AttributesOfFirstCell(emulator) & CharacterAttributes.Reverse);
    }

    // The TDV 2200 left this list on 12 December 2026: its ROM ignores SGR outside the SGR
    // position (csi_m, U93 3B3A), as the 2215 does. Its own test is in TdvGraphicRenditionModeTests.
    [Theory]
    [InlineData("TDV1200")]
    public void TheOtherModelsStillObeySgrInAttr(string type)
    {
        var emulator = EmulatorFactory.CreateEmulator(type, 80, 25, 100);

        Send(emulator, Escape + "[62l" + Escape + "[7mX");

        Assert.Equal(CharacterAttributes.Reverse, AttributesOfFirstCell(emulator) & CharacterAttributes.Reverse);
    }

    [Fact]
    public void Tdv1200GrmStopsAtUnderlineAndStillObeysSgr()
    {
        // ND-12054-1 5.64: mode 62 has RESET ATTRIBUTE and SET UNDERLINE only, no SGR position;
        // SGR is obeyed in both (BUGS.md B50, Ronny 4 December 2026).
        var emulator = EmulatorFactory.CreateEmulator("TDV1200", 80, 25, 100);

        Send(emulator, Escape + "[62l" + Escape + "[62h" + Escape + "[62h" + Escape + "[7mX");

        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Underline, ((TDVEmulatorBase)emulator).GraphicRenditionMode);
        Assert.Equal(CharacterAttributes.Reverse, AttributesOfFirstCell(emulator) & CharacterAttributes.Reverse);
    }

    [Fact]
    public void Tdv2200GrmStillWalksToSgr()
    {
        var emulator = EmulatorFactory.CreateEmulator("TDV2200", 80, 25, 100);

        Send(emulator, Escape + "[62l" + Escape + "[62h" + Escape + "[62h");

        Assert.Equal(TDVEmulatorBase.TDVGraphicRenditionMode.Sgr, ((TDVEmulatorBase)emulator).GraphicRenditionMode);
    }
}
