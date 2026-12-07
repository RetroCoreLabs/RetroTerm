//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Input;
using Xunit;

namespace RetroTerm.Tests.TDV;

/// <summary>
/// Unit tests for Alt+key combinations as alternative input method for TDV special keys.
/// These tests verify that Alt+letter/number combinations correctly map to TDV-specific keys
/// that are not available on a standard PC keyboard.
/// Sequences are TDV-native CSI nn _ format from TDV2200KeyRegistry.
/// </summary>
[Collection("TDVKeyBinding")]
public class TDV2200AltKeyUnitTests
{
    private readonly ITestOutputHelper _output;
    private readonly TDV2200KeyboardMapper _mapper;

    public TDV2200AltKeyUnitTests(ITestOutputHelper output)
    {
        _output = output;
        // Ensure default key binding configuration for consistent test behavior
        TDVKeyBindingConfiguration.ResetForTesting();
        _mapper = new TDV2200KeyboardMapper();
    }

    #region Alt+Letter Application Key Tests

    [Fact]
    public void AltH_ShouldMapToHELP()
    {
        var result = _mapper.MapKey(72, KeyModifiers.Alt, TerminalModes.None); // VK_H = 72
        Assert.Equal("\x1b[46_", result);
        _output.WriteLine("Alt+H = HJELP: PASS");
    }

    [Fact]
    public void AltD_ShouldMapToFieldLeft()
    {
        var result = _mapper.MapKey(68, KeyModifiers.Alt, TerminalModes.None); // VK_D = 68
        Assert.Equal("\x1b[34_", result);
        _output.WriteLine("Alt+D = FieldLeft: PASS");
    }

    [Fact]
    public void AltU_ShouldMapToFUNC()
    {
        var result = _mapper.MapKey(85, KeyModifiers.Alt, TerminalModes.None); // VK_U = 85
        Assert.Equal("\x1b[42_", result);
        _output.WriteLine("Alt+U = FUNK: PASS");
    }

    [Fact]
    public void AltP_ShouldMapToPRINT()
    {
        var result = _mapper.MapKey(80, KeyModifiers.Alt, TerminalModes.None); // VK_P = 80
        Assert.Equal("\x1b[44_", result);
        _output.WriteLine("Alt+P = SKRIV: PASS");
    }

    [Fact]
    public void AltX_ShouldMapToSLUTT()
    {
        var result = _mapper.MapKey(88, KeyModifiers.Alt, TerminalModes.None); // VK_X = 88
        Assert.Equal("\x1b[48_", result);
        _output.WriteLine("Alt+X = SLUTT: PASS");
    }

    [Fact]
    public void AltBackspace_ShouldMapToANGRE()
    {
        var result = _mapper.MapKey(8, KeyModifiers.Alt, TerminalModes.None); // VK_BACK = 8
        Assert.Equal("\x1b[30_", result);
        _output.WriteLine("Alt+Backspace = ANGRE: PASS");
    }

    [Fact]
    public void AltM_ShouldMapToMERK()
    {
        var result = _mapper.MapKey(77, KeyModifiers.Alt, TerminalModes.None); // VK_M = 77
        Assert.Equal("\x1b[00_", result);
        _output.WriteLine("Alt+M = MERK: PASS");
    }

    [Fact]
    public void AltF_ShouldMapToFELT()
    {
        var result = _mapper.MapKey(70, KeyModifiers.Alt, TerminalModes.None); // VK_F = 70
        Assert.Equal("\x1b[02_", result);
        _output.WriteLine("Alt+F = FELT: PASS");
    }

    [Fact]
    public void AltS_ShouldMapToSTRYK()
    {
        var result = _mapper.MapKey(83, KeyModifiers.Alt, TerminalModes.None); // VK_S = 83
        Assert.Equal("\x1b[10_", result);
        _output.WriteLine("Alt+S = STRYK: PASS");
    }

    #endregion

    #region Alt+Letter Editing Key Tests

    [Fact]
    public void AltK_ShouldMapToCOPY()
    {
        var result = _mapper.MapKey(75, KeyModifiers.Alt, TerminalModes.None); // VK_K = 75
        Assert.Equal("\x1b[12_", result);
        _output.WriteLine("Alt+K = KOPI: PASS");
    }

    [Fact]
    public void AltV_ShouldMapToAVSN()
    {
        var result = _mapper.MapKey(86, KeyModifiers.Alt, TerminalModes.None); // VK_V = 86
        Assert.Equal("\x1b[04_", result);
        _output.WriteLine("Alt+V = AVSN: PASS");
    }

    [Fact]
    public void AltJ_ShouldMapToJUST()
    {
        var result = _mapper.MapKey(74, KeyModifiers.Alt, TerminalModes.None); // VK_J = 74
        Assert.Equal("\x1b[24_", result);
        _output.WriteLine("Alt+J = JUST: PASS");
    }

    [Fact]
    public void AltA_ShouldMapToANGRE()
    {
        var result = _mapper.MapKey(65, KeyModifiers.Alt, TerminalModes.None); // VK_A = 65
        Assert.Equal("\x1b[30_", result);
        _output.WriteLine("Alt+A = ANGRE: PASS");
    }

    [Fact]
    public void AltL_ShouldMapToFIELD()
    {
        var result = _mapper.MapKey(76, KeyModifiers.Alt, TerminalModes.None); // VK_L = 76
        Assert.Equal("\x1b[02_", result);
        _output.WriteLine("Alt+L = FELT: PASS");
    }

    [Fact]
    public void AltR_ShouldMapToTabLeft()
    {
        var result = _mapper.MapKey(82, KeyModifiers.Alt, TerminalModes.None); // VK_R = 82
        Assert.Equal("\x1b[38_", result);
        _output.WriteLine("Alt+R = TabLeft: PASS");
    }

    [Fact]
    public void AltE_ShouldMapToNewParagraph()
    {
        var result = _mapper.MapKey(69, KeyModifiers.Alt, TerminalModes.None); // VK_E = 69
        Assert.Equal("\x1b[86_", result);
        _output.WriteLine("Alt+E = NewParagraph: PASS");
    }

    [Fact]
    public void AltW_ShouldMapToParentheses()
    {
        var result = _mapper.MapKey(87, KeyModifiers.Alt, TerminalModes.None); // VK_W = 87
        Assert.Equal("\x1b[18_", result);
        _output.WriteLine("Alt+W = Parentheses: PASS");
    }

    [Fact]
    public void AltI_ShouldMapToEKSP_INNS()
    {
        // D99 EKSP INNS in the shared TDV 2200 spec PC key map, default since 7 December 2026.
        var result = _mapper.MapKey(73, KeyModifiers.Alt, TerminalModes.None); // VK_I = 73
        Assert.Equal("\x1b[82_", result);
    }

    #endregion

    #region Alt+Number PUSH Key Tests

    [Theory]
    [InlineData(49, 1)] // VK_1
    [InlineData(50, 2)] // VK_2
    [InlineData(51, 3)] // VK_3
    [InlineData(52, 4)] // VK_4
    [InlineData(53, 5)] // VK_5
    [InlineData(54, 6)] // VK_6
    [InlineData(55, 7)] // VK_7
    [InlineData(56, 8)] // VK_8
    public void AltNumber_ShouldMapToPUSHKey(int vkCode, int pushNum)
    {
        // Program the PUSH key with a test string
        TDVPushKeyConfiguration.ResetForTesting();
        var testString = $"PUSH{pushNum}";
        TDVPushKeyConfiguration.Instance.ProgramKey(pushNum, testString);

        var result = _mapper.MapKey(vkCode, KeyModifiers.Alt, TerminalModes.None);
        Assert.Equal(testString, result);
        _output.WriteLine($"Alt+{pushNum} = PUSH{pushNum}: PASS");
    }

    #endregion

    #region Alt+Navigation Key Tests

    [Fact]
    public void AltDelete_ShouldMapToREMOVE()
    {
        var result = _mapper.MapKey(46, KeyModifiers.Alt, TerminalModes.None); // VK_DELETE = 46
        Assert.Equal("\x1b[10_", result);
        _output.WriteLine("Alt+Delete = STRYK: PASS");
    }

    // keyboard-spec.md section 6.3: RollUp (D47, ESC[28_) is the Page Up key and RollDown
    // (D49, ESC[32_) is Page Down. Until 27 September 2026 these two tests pinned the reverse,
    // written from the code rather than the spec, which is why the crossed keys stayed green.
    [Fact]
    public void AltPageUp_ShouldMapToRollUp()
    {
        var result = _mapper.MapKey(33, KeyModifiers.Alt, TerminalModes.None); // VK_PRIOR = 33
        Assert.Equal("\x1b[28_", result);
        _output.WriteLine("Alt+PageUp = ROLLUP: PASS");
    }

    [Fact]
    public void AltPageDown_ShouldMapToRollDown()
    {
        var result = _mapper.MapKey(34, KeyModifiers.Alt, TerminalModes.None); // VK_NEXT = 34
        Assert.Equal("\x1b[32_", result);
        _output.WriteLine("Alt+PageDown = ROLLDN: PASS");
    }

    #endregion

    #region Comprehensive Alt+Letter Test

    [Theory]
    [InlineData(72, "\x1b[46_", "HJELP")]       // Alt+H → G53
    [InlineData(68, "\x1b[34_", "FieldLeft")]      // Alt+D -> C47 FieldLeft (spec map)
    [InlineData(85, "\x1b[42_", "FUNK")]         // Alt+U → G51
    [InlineData(80, "\x1b[44_", "SKRIV")]        // Alt+P → G52
    [InlineData(88, "\x1b[48_", "SLUTT")]    // Alt+X -> G54 SLUTT (spec map)
    [InlineData(8, "\x1b[30_", "ANGRE")]          // Alt+Backspace → D48
    [InlineData(77, "\x1b[00_", "MERK")]         // Alt+M -> G9 MERK (spec map)
    [InlineData(70, "\x1b[02_", "FELT")]       // Alt+F -> G10 FELT (spec map)
    [InlineData(83, "\x1b[10_", "STRYK")]         // Alt+S -> G47 STRYK (spec map)
    [InlineData(75, "\x1b[12_", "KOPI")]         // Alt+K → G48
    [InlineData(86, "\x1b[04_", "AVSN")]        // Alt+V -> G11 AVSN (spec map)
    [InlineData(74, "\x1b[24_", "JUST")]         // Alt+J → E48
    [InlineData(65, "\x1b[30_", "ANGRE")]         // Alt+A -> D48 ANGRE (spec map)
    [InlineData(76, "\x1b[02_", "FELT")]         // Alt+L → G10
    [InlineData(82, "\x1b[38_", "TabLeft")]         // Alt+R -> A47 TabLeft (spec map)
    [InlineData(69, "\x1b[86_", "NewParagraph")]         // Alt+E -> E13 NewParagraph (spec map)
    [InlineData(87, "\x1b[18_", "Parentheses")]          // Alt+W -> F48 Parentheses (spec map)
    [InlineData(73, "\x1b[82_", "EKSP_INNS")] // Alt+I -> D99 EKSP_INNS (spec map)
    public void AllAltLetterKeys_ShouldMapCorrectly(int vkCode, string expected, string keyName)
    {
        var result = _mapper.MapKey(vkCode, KeyModifiers.Alt, TerminalModes.None);
        Assert.Equal(expected, result);
        _output.WriteLine($"Alt+{(char)vkCode} = {keyName}: PASS");
    }

    #endregion

    #region TDV1200 Alt+Key Tests

    [Fact]
    public void TDV1200_AltH_ShouldMapToHELP()
    {
        var mapper = new TDV1200KeyboardMapper();
        var result = mapper.MapKey(72, KeyModifiers.Alt, TerminalModes.None);
        Assert.Equal("\x1b[46_", result);
        _output.WriteLine("TDV1200 Alt+H = HJELP: PASS");
    }

    [Fact]
    public void TDV1200_AltD_ShouldMapToFieldLeft()
    {
        var mapper = new TDV1200KeyboardMapper();
        var result = mapper.MapKey(68, KeyModifiers.Alt, TerminalModes.None);
        Assert.Equal("\x1b[34_", result);
        _output.WriteLine("TDV1200 Alt+D = FieldLeft: PASS");
    }

    [Fact]
    public void TDV1200_AltK_ShouldMapToCOPY()
    {
        var mapper = new TDV1200KeyboardMapper();
        var result = mapper.MapKey(75, KeyModifiers.Alt, TerminalModes.None);
        Assert.Equal("\x1b[12_", result);
        _output.WriteLine("TDV1200 Alt+K = KOPI: PASS");
    }

    [Fact]
    public void TDV1200_AltV_ShouldMapToAVSN()
    {
        var mapper = new TDV1200KeyboardMapper();
        var result = mapper.MapKey(86, KeyModifiers.Alt, TerminalModes.None);
        Assert.Equal("\x1b[04_", result);
        _output.WriteLine("TDV1200 Alt+V = AVSN: PASS");
    }

    #endregion

    #region TDV2215 Alt+Key Tests

    [Fact]
    public void TDV2215_AltH_ShouldMapToHELP()
    {
        var mapper = new TDV2215KeyboardMapper();
        var result = mapper.MapKey(72, KeyModifiers.Alt, TerminalModes.None);
        Assert.Equal("\x1b[46_", result);
        _output.WriteLine("TDV2215 Alt+H = HJELP: PASS");
    }

    [Fact]
    public void TDV2215_AltD_ShouldMapToFieldLeft()
    {
        var mapper = new TDV2215KeyboardMapper();
        var result = mapper.MapKey(68, KeyModifiers.Alt, TerminalModes.None);
        Assert.Equal("\x1b[34_", result);
        _output.WriteLine("TDV2215 Alt+D = FieldLeft: PASS");
    }

    [Fact]
    public void TDV2215_AltU_ShouldMapToFUNC()
    {
        var mapper = new TDV2215KeyboardMapper();
        var result = mapper.MapKey(85, KeyModifiers.Alt, TerminalModes.None);
        Assert.Equal("\x1b[42_", result);
        _output.WriteLine("TDV2215 Alt+U = FUNK: PASS");
    }

    #endregion

    #region Alt+Letter Keys the Spec Map Added

    // Until 7 December 2026 these eight Alt letters sent nothing. The shared TDV 2200 spec's PC key
    // map (pc-keymap.json, from the nd-120 terminal's Alt keys) gives each a 4580 key, and Ronny
    // decided that map is RetroTerm's default (docs\PLAN.md T1c).
    [Theory]
    [InlineData(66, "\x1b[22_")] // Alt+B -> E47 << >>
    [InlineData(71, "\x1b[36_")] // Alt+G -> C49 FieldRight
    [InlineData(78, "\x1b[06_")] // Alt+N -> G12 SETN
    [InlineData(79, "\x1b[08_")] // Alt+O -> G13 ORD
    [InlineData(81, "\x1b[20_")] // Alt+Q -> F49 /aaa aaa
    [InlineData(84, "\x1b[40_")] // Alt+T -> A49 TABRight
    [InlineData(89, "\x1b[14_")] // Alt+Y -> G49 FLYTT
    [InlineData(90, "\x1b[84_")] // Alt+Z -> C99 Squiggle
    public void AltLettersTheSpecMapAdded_SendTheirKey(int vkCode, string expected)
    {
        var result = _mapper.MapKey(vkCode, KeyModifiers.Alt, TerminalModes.None);
        Assert.Equal(expected, result);
    }

    #endregion

    #region Alt+Number 9 and 0 Should Not Map to PUSH

    [Theory]
    [InlineData(48)] // VK_0
    [InlineData(57)] // VK_9
    public void Alt9And0_ShouldNotMapToPUSH(int vkCode)
    {
        var result = _mapper.MapKey(vkCode, KeyModifiers.Alt, TerminalModes.None);
        // PUSH keys are only 1-8, so 0 and 9 should not produce PUSH sequences
        Assert.Null(result);
        _output.WriteLine($"Alt+{vkCode - 48} = null (no PUSH key): PASS");
    }

    #endregion
}
