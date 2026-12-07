//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Input;
using Xunit;

namespace RetroTerm.Tests.TDV
{
    /// <summary>
    /// Comprehensive keyboard tests for all TDV terminal models
    /// Tests both C0 control codes and ESC sequences with modifiers
    /// </summary>
    [Collection("TDVKeyBinding")]
    public class TDVKeyboardComprehensiveTests
    {
        public TDVKeyboardComprehensiveTests()
        {
            // Ensure tests use default key binding configuration regardless of user config file
            TDVKeyBindingConfiguration.ResetForTesting();
        }

        #region TDV1200 Tests

        [Theory]
        [InlineData(38, KeyModifiers.None, "\x1c")]  // Up → FS (0x1C)
        [InlineData(40, KeyModifiers.None, "\x0b")]  // Down → VT (0x0B)
        [InlineData(39, KeyModifiers.None, "\x18")]  // Right → CAN (0x18)
        [InlineData(37, KeyModifiers.None, "\x08")]  // Left → BS (0x08)
        [InlineData(36, KeyModifiers.None, "\x1d")]  // Home in TDV2115 mode → GS (0x1D), same in both modes
        public void TDV1200_ArrowKeys_In2115Mode_SendC0Codes(int keyCode, KeyModifiers modifiers, string expected)
        {
            var mapper = new TDV1200KeyboardMapper();
            // C0 control codes are sent when TDV2115Mode is active
            var result = mapper.MapKey(keyCode, modifiers, TerminalModes.TDV2115Mode);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(38, KeyModifiers.Shift, "\x1c")]  // Shift+Up → same C0 (AlwaysSameCode)
        [InlineData(38, KeyModifiers.Ctrl, "\x1c")]   // Ctrl+Up → same C0 (AlwaysSameCode)
        [InlineData(39, KeyModifiers.Shift, "\x18")]   // Shift+Right → same C0 (AlwaysSameCode)
        [InlineData(39, KeyModifiers.Ctrl, "\x18")]    // Ctrl+Right → same C0 (AlwaysSameCode)
        public void TDV1200_ArrowKeys_WithModifiers_SendC0Codes(int keyCode, KeyModifiers modifiers, string expected)
        {
            var mapper = new TDV1200KeyboardMapper();
            var result = mapper.MapKey(keyCode, modifiers, TerminalModes.None);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(38, KeyModifiers.Alt)]   // Alt+Up → no binding, step 3 skips Alt → null
        [InlineData(39, KeyModifiers.Alt)]   // Alt+Right → no binding, step 3 skips Alt → null
        public void TDV1200_ArrowKeys_WithAlt_ReturnNull(int keyCode, KeyModifiers modifiers)
        {
            var mapper = new TDV1200KeyboardMapper();
            var result = mapper.MapKey(keyCode, modifiers, TerminalModes.None);
            Assert.Null(result);
        }

        [Theory]
        [InlineData(72, "\x1b[46_")]    // Alt+H → HJELP (G53)
        [InlineData(68, "\x1b[34_")]    // Alt+D -> C47 FieldLeft (spec map)
        [InlineData(85, "\x1b[42_")]    // Alt+U → FUNK (G51)
        [InlineData(80, "\x1b[44_")]    // Alt+P → SKRIV (G52)
        [InlineData(75, "\x1b[12_")]    // Alt+K → KOPI (G48)
        [InlineData(86, "\x1b[04_")]    // Alt+V -> G11 AVSN (spec map)
        public void TDV1200_AltLetter_SendsSpecialKeys(int keyCode, string expected)
        {
            var mapper = new TDV1200KeyboardMapper();
            var result = mapper.MapKey(keyCode, KeyModifiers.Alt, TerminalModes.None);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(112, 1)]   // F1 presses P1 (G1)
        [InlineData(113, 2)]   // F2 presses P2
        [InlineData(114, 3)]
        [InlineData(115, 4)]
        [InlineData(116, 5)]
        [InlineData(117, 6)]
        [InlineData(118, 7)]
        [InlineData(119, 8)]   // F8 presses P8 (G8)
        public void TDV1200_FunctionKeys_PressThePushKeys(int keyCode, int pushKey)
        {
            // Since 7 December 2026 PC F1 to F8 press P1 to P8 (shared TDV 2200 spec PC key map,
            // docs\PLAN.md T1c); until then they pressed the TDV's F1 to F8. A PUSH key sends what
            // the host programmed into it.
            TDVPushKeyConfiguration.ResetForTesting();
            TDVPushKeyConfiguration.Instance.ProgramKey(pushKey, "push" + pushKey);
            var mapper = new TDV1200KeyboardMapper();
            var result = mapper.MapKey(keyCode, KeyModifiers.None, TerminalModes.None);
            Assert.Equal("push" + pushKey, result);
        }

        [Theory]
        [InlineData(120, "\x1b[46_")]   // F9 presses HJELP (G53)
        [InlineData(121, "\x1b[42_")]   // F10 presses FUNK (G51)
        [InlineData(122, "\x1b[46_")]   // F11 presses HJELP (G53)
        [InlineData(123, "\x1b[48_")]   // F12 presses SLUTT (G54)
        public void TDV1200_FunctionKeys_F9ToF12_PressTheSpecMapKeys(int keyCode, string expected)
        {
            // Until 7 December 2026 these sent nothing; the shared TDV 2200 spec PC key map binds them.
            var mapper = new TDV1200KeyboardMapper();
            Assert.Equal(expected, mapper.MapKey(keyCode, KeyModifiers.None, TerminalModes.None));
        }

        #endregion

        #region TDV2215 Tests

        [Theory]
        [InlineData(38, KeyModifiers.None, "\x1c")]  // Up → FS (0x1C)
        [InlineData(40, KeyModifiers.None, "\x0b")]  // Down → VT (0x0B)
        [InlineData(39, KeyModifiers.None, "\x18")]  // Right → CAN (0x18)
        [InlineData(37, KeyModifiers.None, "\x08")]  // Left → BS (0x08)
        [InlineData(36, KeyModifiers.None, "\x1d")]  // Home in TDV2115 mode → GS (0x1D), same in both modes
        public void TDV2215_ArrowKeys_In2115Mode_SendC0Codes(int keyCode, KeyModifiers modifiers, string expected)
        {
            var mapper = new TDV2215KeyboardMapper();
            // C0 control codes are sent when TDV2115Mode is active
            var result = mapper.MapKey(keyCode, modifiers, TerminalModes.TDV2115Mode);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(38, KeyModifiers.Shift, "\x1c")]  // Shift+Up → same C0 (AlwaysSameCode)
        [InlineData(38, KeyModifiers.Ctrl, "\x1c")]   // Ctrl+Up → same C0 (AlwaysSameCode)
        public void TDV2215_ArrowKeys_WithModifiers_SendC0Codes(int keyCode, KeyModifiers modifiers, string expected)
        {
            var mapper = new TDV2215KeyboardMapper();
            var result = mapper.MapKey(keyCode, modifiers, TerminalModes.None);
            Assert.Equal(expected, result);
        }

        [Fact]
        public void TDV2215_ArrowKeys_WithAlt_ReturnNull()
        {
            var mapper = new TDV2215KeyboardMapper();
            var result = mapper.MapKey(38, KeyModifiers.Alt, TerminalModes.None);
            Assert.Null(result);
        }

        [Theory]
        [InlineData(72, "\x1b[46_")]    // Alt+H → HJELP (G53)
        [InlineData(68, "\x1b[34_")]    // Alt+D -> C47 FieldLeft (spec map)
        [InlineData(85, "\x1b[42_")]    // Alt+U → FUNK (G51)
        public void TDV2215_AltLetter_SendsSpecialKeys(int keyCode, string expected)
        {
            var mapper = new TDV2215KeyboardMapper();
            var result = mapper.MapKey(keyCode, KeyModifiers.Alt, TerminalModes.None);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(112, 1)]   // F1 presses P1 (G1)
        [InlineData(113, 2)]   // F2 presses P2
        [InlineData(114, 3)]
        [InlineData(115, 4)]
        [InlineData(116, 5)]
        [InlineData(117, 6)]
        [InlineData(118, 7)]
        [InlineData(119, 8)]   // F8 presses P8 (G8)
        public void TDV2215_FunctionKeys_PressThePushKeys(int keyCode, int pushKey)
        {
            // Since 7 December 2026 PC F1 to F8 press P1 to P8 (shared TDV 2200 spec PC key map,
            // docs\PLAN.md T1c); until then they pressed the TDV's F1 to F8. A PUSH key sends what
            // the host programmed into it.
            TDVPushKeyConfiguration.ResetForTesting();
            TDVPushKeyConfiguration.Instance.ProgramKey(pushKey, "push" + pushKey);
            var mapper = new TDV2215KeyboardMapper();
            var result = mapper.MapKey(keyCode, KeyModifiers.None, TerminalModes.None);
            Assert.Equal("push" + pushKey, result);
        }

        [Theory]
        [InlineData(120, "\x1b[46_")]   // F9 presses HJELP (G53)
        [InlineData(121, "\x1b[42_")]   // F10 presses FUNK (G51)
        [InlineData(122, "\x1b[46_")]   // F11 presses HJELP (G53)
        [InlineData(123, "\x1b[48_")]   // F12 presses SLUTT (G54)
        public void TDV2215_FunctionKeys_F9ToF12_PressTheSpecMapKeys(int keyCode, string expected)
        {
            // Until 7 December 2026 these sent nothing; the shared TDV 2200 spec PC key map binds them.
            var mapper = new TDV2215KeyboardMapper();
            Assert.Equal(expected, mapper.MapKey(keyCode, KeyModifiers.None, TerminalModes.None));
        }

        [Theory]
        [InlineData(124)]   // F13 (VK 124) → no TDV equivalent
        [InlineData(131)]   // F20 (VK 131) → no TDV equivalent
        public void TDV2215_FunctionKeys_NoTDVEquivalent_ReturnNull(int keyCode)
        {
            var mapper = new TDV2215KeyboardMapper();
            var result = mapper.MapKey(keyCode, KeyModifiers.None, TerminalModes.None);
            Assert.Null(result);
        }

        #endregion

        #region TDV2200 Tests

        [Theory]
        [InlineData(38, KeyModifiers.None, "\x1c")]  // Up → FS (0x1C)
        [InlineData(40, KeyModifiers.None, "\x0b")]  // Down → VT (0x0B)
        [InlineData(39, KeyModifiers.None, "\x18")]  // Right → CAN (0x18)
        [InlineData(37, KeyModifiers.None, "\x08")]  // Left → BS (0x08)
        [InlineData(36, KeyModifiers.None, "\x1d")]  // Home in TDV2115 mode → GS (0x1D), same in both modes
        public void TDV2200_ArrowKeys_In2115Mode_SendC0Codes(int keyCode, KeyModifiers modifiers, string expected)
        {
            var mapper = new TDV2200KeyboardMapper();
            // C0 control codes are sent when TDV2115Mode is active
            var result = mapper.MapKey(keyCode, modifiers, TerminalModes.TDV2115Mode);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(38, KeyModifiers.Shift, "\x1c")]  // Shift+Up → same C0 (AlwaysSameCode)
        [InlineData(38, KeyModifiers.Ctrl, "\x1c")]   // Ctrl+Up → same C0 (AlwaysSameCode)
        [InlineData(40, KeyModifiers.Shift, "\x0b")]   // Shift+Down → same C0 (AlwaysSameCode)
        [InlineData(39, KeyModifiers.Shift, "\x18")]   // Shift+Right → same C0 (AlwaysSameCode)
        [InlineData(37, KeyModifiers.Shift, "\x08")]   // Shift+Left → same C0 (AlwaysSameCode)
        public void TDV2200_ArrowKeys_WithModifiers_SendC0Codes(int keyCode, KeyModifiers modifiers, string expected)
        {
            var mapper = new TDV2200KeyboardMapper();
            var result = mapper.MapKey(keyCode, modifiers, TerminalModes.None);
            Assert.Equal(expected, result);
        }

        [Fact]
        public void TDV2200_ArrowKeys_WithAlt_ReturnNull()
        {
            var mapper = new TDV2200KeyboardMapper();
            var result = mapper.MapKey(38, KeyModifiers.Alt, TerminalModes.None);
            Assert.Null(result);
        }

        [Theory]
        [InlineData(72, "\x1b[46_")]    // Alt+H → HJELP (G53)
        [InlineData(68, "\x1b[34_")]    // Alt+D -> C47 FieldLeft (spec map)
        [InlineData(85, "\x1b[42_")]    // Alt+U → FUNK (G51)
        [InlineData(80, "\x1b[44_")]    // Alt+P → SKRIV (G52)
        [InlineData(88, "\x1b[48_")]    // Alt+X -> G54 SLUTT (spec map)
        [InlineData(8, "\x1b[30_")]     // Alt+Backspace → ANGRE (D48)
        [InlineData(77, "\x1b[00_")]    // Alt+M -> G9 MERK (spec map)
        [InlineData(70, "\x1b[02_")]    // Alt+F -> G10 FELT (spec map)
        [InlineData(83, "\x1b[10_")]    // Alt+S -> G47 STRYK (spec map)
        [InlineData(75, "\x1b[12_")]    // Alt+K → KOPI (G48)
        [InlineData(86, "\x1b[04_")]    // Alt+V -> G11 AVSN (spec map)
        [InlineData(74, "\x1b[24_")]    // Alt+J → JUST (E48)
        [InlineData(65, "\x1b[30_")]    // Alt+A -> D48 ANGRE (spec map)
        [InlineData(76, "\x1b[02_")]    // Alt+L → FELT (G10)
        [InlineData(82, "\x1b[38_")]    // Alt+R -> A47 TabLeft (spec map)
        [InlineData(69, "\x1b[86_")]    // Alt+E -> E13 NewParagraph (spec map)
        [InlineData(87, "\x1b[18_")]    // Alt+W -> F48 Parentheses (spec map)
        [InlineData(73, "\x1b[82_")]    // Alt+I -> D99 EKSP_INNS (spec map)
        public void TDV2200_AltLetter_SendsSpecialKeys(int keyCode, string expected)
        {
            var mapper = new TDV2200KeyboardMapper();
            var result = mapper.MapKey(keyCode, KeyModifiers.Alt, TerminalModes.None);
            Assert.Equal(expected, result);
        }

        [Theory]
        [InlineData(49, 1)]  // Alt+1 → PUSH1
        [InlineData(50, 2)]  // Alt+2 → PUSH2
        [InlineData(56, 8)]  // Alt+8 → PUSH8
        public void TDV2200_AltNumber_SendsPushKeys(int keyCode, int pushNum)
        {
            TDVPushKeyConfiguration.ResetForTesting();
            var testString = $"P{pushNum}";
            TDVPushKeyConfiguration.Instance.ProgramKey(pushNum, testString);

            var mapper = new TDV2200KeyboardMapper();
            var result = mapper.MapKey(keyCode, KeyModifiers.Alt, TerminalModes.None);
            Assert.Equal(testString, result);
        }

        [Theory]
        [InlineData(112, 1)]   // F1 presses P1 (G1)
        [InlineData(113, 2)]   // F2 presses P2
        [InlineData(114, 3)]
        [InlineData(115, 4)]
        [InlineData(116, 5)]
        [InlineData(117, 6)]
        [InlineData(118, 7)]
        [InlineData(119, 8)]   // F8 presses P8 (G8)
        public void TDV2200_FunctionKeys_PressThePushKeys(int keyCode, int pushKey)
        {
            // Since 7 December 2026 PC F1 to F8 press P1 to P8 (shared TDV 2200 spec PC key map,
            // docs\PLAN.md T1c); until then they pressed the TDV's F1 to F8. A PUSH key sends what
            // the host programmed into it.
            TDVPushKeyConfiguration.ResetForTesting();
            TDVPushKeyConfiguration.Instance.ProgramKey(pushKey, "push" + pushKey);
            var mapper = new TDV2200KeyboardMapper();
            var result = mapper.MapKey(keyCode, KeyModifiers.None, TerminalModes.None);
            Assert.Equal("push" + pushKey, result);
        }

        [Theory]
        [InlineData(120, "\x1b[46_")]   // F9 presses HJELP (G53)
        [InlineData(121, "\x1b[42_")]   // F10 presses FUNK (G51)
        [InlineData(122, "\x1b[46_")]   // F11 presses HJELP (G53)
        [InlineData(123, "\x1b[48_")]   // F12 presses SLUTT (G54)
        public void TDV2200_FunctionKeys_F9ToF12_PressTheSpecMapKeys(int keyCode, string expected)
        {
            // Until 7 December 2026 these sent nothing; the shared TDV 2200 spec PC key map binds them.
            var mapper = new TDV2200KeyboardMapper();
            Assert.Equal(expected, mapper.MapKey(keyCode, KeyModifiers.None, TerminalModes.None));
        }

        [Theory]
        [InlineData(124)]   // F13 (VK 124) → no TDV equivalent
        [InlineData(131)]   // F20 (VK 131) → no TDV equivalent
        public void TDV2200_FunctionKeys_NoTDVEquivalent_ReturnNull(int keyCode)
        {
            var mapper = new TDV2200KeyboardMapper();
            var result = mapper.MapKey(keyCode, KeyModifiers.None, TerminalModes.None);
            Assert.Null(result);
        }

        [Theory]
        [InlineData(46, KeyModifiers.Alt, "\x1b[10_")]   // Alt+Delete → STRYK (G47)
        [InlineData(33, KeyModifiers.Alt, "\x1B[28_")]   // Alt+PageUp → ROLLUP (D47), spec section 6.3
        [InlineData(34, KeyModifiers.Alt, "\x1B[32_")]   // Alt+PageDown → ROLLDN (D49)
        public void TDV2200_AltNavigation_SendsSpecialKeys(int keyCode, KeyModifiers modifiers, string expected)
        {
            var mapper = new TDV2200KeyboardMapper();
            var result = mapper.MapKey(keyCode, modifiers, TerminalModes.None);
            Assert.Equal(expected, result);
        }

        #endregion

        #region KeyboardMapperFactory Tests

        [Fact]
        public void KeyboardMapperFactory_TDV2200Emulator_CreatesCorrectMapper()
        {
            // Test that "TDV2200Emulator" (with suffix) creates TDV2200KeyboardMapper
            var mapper = KeyboardMapperFactory.CreateMapper("TDV2200Emulator");
            Assert.IsType<TDV2200KeyboardMapper>(mapper);
        }

        [Fact]
        public void KeyboardMapperFactory_TDV2200_CreatesCorrectMapper()
        {
            // Test that "TDV2200" (without suffix) also works
            var mapper = KeyboardMapperFactory.CreateMapper("TDV2200");
            Assert.IsType<TDV2200KeyboardMapper>(mapper);
        }

        [Fact]
        public void KeyboardMapperFactory_TDV2215Emulator_CreatesCorrectMapper()
        {
            var mapper = KeyboardMapperFactory.CreateMapper("TDV2215Emulator");
            Assert.IsType<TDV2215KeyboardMapper>(mapper);
        }

        [Fact]
        public void KeyboardMapperFactory_TDV1200Emulator_CreatesCorrectMapper()
        {
            var mapper = KeyboardMapperFactory.CreateMapper("TDV1200Emulator");
            Assert.IsType<TDV1200KeyboardMapper>(mapper);
        }

        #endregion

        #region C0 Control Code Tests (All TDV Models)

        [Theory]
        [InlineData(typeof(TDV1200KeyboardMapper))]
        [InlineData(typeof(TDV2215KeyboardMapper))]
        [InlineData(typeof(TDV2200KeyboardMapper))]
        public void AllTDV_ArrowKeys_In2115Mode_SendC0ControlCodes(Type mapperType)
        {
            var mapper = (IKeyboardMapper)Activator.CreateInstance(mapperType)!;

            // In TDV2115 mode, arrow keys send C0 control codes
            var up = mapper.MapKey(38, KeyModifiers.None, TerminalModes.TDV2115Mode);
            var down = mapper.MapKey(40, KeyModifiers.None, TerminalModes.TDV2115Mode);
            var right = mapper.MapKey(39, KeyModifiers.None, TerminalModes.TDV2115Mode);
            var left = mapper.MapKey(37, KeyModifiers.None, TerminalModes.TDV2115Mode);
            var home = mapper.MapKey(36, KeyModifiers.None, TerminalModes.TDV2115Mode);

            // Assert C0 codes (single byte control codes)
            Assert.Equal("\x1c", up);      // FS
            Assert.Equal("\x0b", down);    // VT
            Assert.Equal("\x18", right);   // CAN
            Assert.Equal("\x08", left);    // BS
            Assert.Equal("\x1d", home);    // GS - same in both modes
        }

        [Theory]
        [InlineData(typeof(TDV1200KeyboardMapper))]
        [InlineData(typeof(TDV2215KeyboardMapper))]
        [InlineData(typeof(TDV2200KeyboardMapper))]
        public void AllTDV_ArrowKeys_InNormalMode_SendC0Codes(Type mapperType)
        {
            var mapper = (IKeyboardMapper)Activator.CreateInstance(mapperType)!;

            // TDV arrow keys send C0 codes from registry (AlwaysSameCode)
            var up = mapper.MapKey(38, KeyModifiers.None, TerminalModes.None);
            var down = mapper.MapKey(40, KeyModifiers.None, TerminalModes.None);
            var right = mapper.MapKey(39, KeyModifiers.None, TerminalModes.None);
            var left = mapper.MapKey(37, KeyModifiers.None, TerminalModes.None);
            var home = mapper.MapKey(36, KeyModifiers.None, TerminalModes.None);

            // Assert C0 codes (TDV native)
            Assert.Equal("\x1c", up);    // FS
            Assert.Equal("\x0b", down);  // VT
            Assert.Equal("\x18", right); // CAN
            Assert.Equal("\x08", left);  // BS
            Assert.Equal("\x1d", home);  // GS
        }

        [Theory]
        [InlineData(typeof(TDV1200KeyboardMapper))]
        [InlineData(typeof(TDV2215KeyboardMapper))]
        [InlineData(typeof(TDV2200KeyboardMapper))]
        public void AllTDV_ArrowKeys_WithModifiers_SendC0Codes(Type mapperType)
        {
            var mapper = (IKeyboardMapper)Activator.CreateInstance(mapperType)!;

            // TDV AlwaysSameCode: modifiers don't change arrow key C0 codes
            var shiftUp = mapper.MapKey(38, KeyModifiers.Shift, TerminalModes.None);
            var ctrlUp = mapper.MapKey(38, KeyModifiers.Ctrl, TerminalModes.None);

            Assert.Equal("\x1c", shiftUp);  // AlwaysSameCode: same C0
            Assert.Equal("\x1c", ctrlUp);   // AlwaysSameCode: same C0
        }

        #endregion
    }
}
