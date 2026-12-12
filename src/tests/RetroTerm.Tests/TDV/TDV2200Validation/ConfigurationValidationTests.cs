//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Text;
using RetroTerm.Core.Terminal.Emulators.TDV;
using Xunit;

namespace RetroTerm.Tests.TDV.TDV2200Validation;

/// <summary>
/// Configuration and Setup validation tests for TDV-2200
/// Tests character set configuration, ISO646 variants, mode switching, non-volatile configuration
/// </summary>
public class ConfigurationValidationTests : TDV2200ValidationTestBase
{
    #region Character Set Configuration

    [Fact]
    public void G0Designation_ShouldSetCharacterSet()
    {
        // Arrange & Act
        SendSequence("\x1b(1"); // Designate Graphics I to G0

        // Assert - G0 should be set to Graphics I
        // Note: May need to check internal state
    }

    [Fact]
    public void G1Designation_ShouldSetCharacterSet()
    {
        // Arrange & Act
        SendSequence("\x1b)1"); // Designate Graphics I to G1

        // Assert - G1 should be set to Graphics I
    }

    [Fact]
    public void G2Designation_ShouldSetCharacterSet()
    {
        // Arrange & Act
        SendSequence("\x1b*1"); // Designate Graphics I to G2

        // Assert - G2 should be set to Graphics I
    }

    [Fact]
    public void G3Designation_ShouldSetCharacterSet()
    {
        // Arrange & Act
        SendSequence("\x1b+1"); // Designate Graphics I to G3

        // Assert - G3 should be set to Graphics I
    }

    [Fact]
    public void SS2SingleShift_ShouldTemporarilySwitch()
    {
        // Arrange & Act
        SendSequence("\x1bN"); // SS2 - Single shift to G2
        SendSequence("A");

        // Assert - Next character should use G2 character set
        var cell = GetCell(0, 0);
        Assert.NotNull(cell);
        if (cell.HasValue)
        {
            Assert.Equal(2, cell.Value.FontNumber); // SS2 should set fontNum to 2
        }
    }

    [Fact]
    public void SS3SingleShift_ShouldTemporarilySwitch()
    {
        // Arrange & Act
        SendSequence("\x1bO"); // SS3 - Single shift to G3
        SendSequence("A");

        // Assert - Next character should use G3 character set
        var cell = GetCell(0, 0);
        Assert.NotNull(cell);
        if (cell.HasValue)
        {
            // The TDV 2200 ROM's ESC O (U93 28D1) maps the next byte onto page 0: 30h-4Fh to code + 50h,
            // 50h-6Fh to code - 50h. It is not a shift into set 3, so this follows the ROM since
            // 12 December 2026, as ESC ( did on 8 December.
            Assert.Equal(2, cell.Value.FontNumber); // A (41h) is page 0 code 91h, set 2
        }
    }

    #endregion

    #region ISO646 Variant Selection

    [Fact]
    public void ISO646Variant_Norwegian_ShouldSetVariant()
    {
        // Arrange & Act
        SendSequence("\x1b%N"); // Norwegian ISO646 variant

        // Assert - Variant should be set
        // Note: May need to check internal state
    }

    [Fact]
    public void ISO646Variant_Swedish_ShouldSetVariant()
    {
        // Arrange & Act
        SendSequence("\x1b%S"); // Swedish ISO646 variant

        // Assert - Variant should be set
    }

    [Fact]
    public void ISO646Variant_Danish_ShouldSetVariant()
    {
        // Arrange & Act
        SendSequence("\x1b%D"); // Danish ISO646 variant

        // Assert - Variant should be set
    }

    [Fact]
    public void ISO646Variant_Finnish_ShouldSetVariant()
    {
        // Arrange & Act
        SendSequence("\x1b%F"); // Finnish ISO646 variant

        // Assert - Variant should be set
    }

    [Fact]
    public void ISO646Variant_German_ShouldSetVariant()
    {
        // Arrange & Act
        SendSequence("\x1b%G"); // German ISO646 variant

        // Assert - Variant should be set
    }

    [Fact]
    public void ISO646Variant_US_ShouldSetVariant()
    {
        // Arrange & Act
        SendSequence("\x1b%U"); // US ISO646 variant

        // Assert - Variant should be set
    }

    #endregion

    #region Mode Switching

    [Fact]
    public void Mode2115Compatibility_ShouldEnable2115Mode()
    {
        // Arrange & Act
        SendSequence("\x1b[66l"); // Enable 2115 compatibility mode

        // Assert - 2115 mode should be enabled
        // Note: May need to check internal state
    }

    [Fact]
    public void ModeSmoothScroll_ShouldEnableSmoothScroll()
    {
        // Arrange & Act
        SendSequence("\x1b[60h"); // Enable smooth scroll mode

        // Assert - Smooth scroll mode should be enabled
    }

    [Fact]
    public void ModeBlink_NDBLWM_ShouldEnableBlink()
    {
        // Arrange & Act
        SendSequence("\x1b[31h"); // Enable blink mode

        // Assert - Blink mode should be enabled
    }

    [Fact]
    public void ModeEnhancedBlink_NDELWM_ShouldEnableEnhancedBlink()
    {
        // Arrange & Act
        SendSequence("\x1b[36h"); // Enable enhanced blink mode

        // Assert - Enhanced blink mode should be enabled
    }

    [Fact]
    public void ModeCursorVisibility_ShouldToggle()
    {
        // Arrange & Act
        SendSequence("\x1b[?25l"); // Hide cursor
        SendSequence("\x1b[?25h"); // Show cursor

        // Assert - Cursor visibility should toggle
    }

    [Fact]
    public void ModeAutoWrap_ShouldToggle()
    {
        // Arrange & Act
        SendSequence("\x1b[?7l"); // Disable auto-wrap
        SendSequence("\x1b[?7h"); // Enable auto-wrap

        // Assert - Auto-wrap mode should toggle
    }

    [Fact]
    public void ModeOrigin_ShouldToggle()
    {
        // Arrange & Act
        SendSequence("\x1b[?6h"); // Enable origin mode
        SendSequence("\x1b[?6l"); // Disable origin mode

        // Assert - Origin mode should toggle
    }

    #endregion

    #region Non-Volatile Configuration

    [Fact]
    public void Reset_RIS_ShouldResetToDefaults()
    {
        // Arrange
        // Until 8 December 2026 this began with CSI 66 l (2115 mode). In 2115 mode the TDV 2200
        // shows every sequence but ESC Q as text (ROM U93 26D2, BUGS.md B48; Ronny decided that day
        // to follow the ROM), so neither the move nor ESC c below would act. The reset is tested in
        // extended operation.
        SendSequence("\x1b[5;10H"); // Move cursor

        // Verify cursor was moved
        var (rowBefore, colBefore) = GetCursorPosition();
        Assert.Equal(4, rowBefore); // Row 5 (0-based) = 4
        Assert.Equal(9, colBefore); // Col 10 (0-based) = 9

        // Act
        SendBytes(0x1B, 0x63); // RIS - Reset to initial state (ESC c)

        // Assert - Should reset to defaults
        var (row, col) = GetCursorPosition();
        Assert.Equal(0, row); // Should be at top
        Assert.Equal(0, col); // Should be at left
    }

    #endregion
}

