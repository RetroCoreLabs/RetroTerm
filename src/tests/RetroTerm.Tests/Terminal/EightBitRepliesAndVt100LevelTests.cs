//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;
using System.Text;

using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Input;

using Xunit;

namespace RetroTerm.Tests.Terminal;

/// <summary>
/// Two rules from the VT420 Programmer Reference (EK-VT420-RM-002), chapter 4: once 8-bit
/// controls are selected (S8C1T or DECSCL) the terminal sends its C1 controls - in its replies as
/// well as its keys - as single 8-bit bytes; and in VT100 mode (DECSCL 61) S8C1T is ignored and the
/// editing keys and most top-row function keys send nothing (Tables 3-1 and 3-6).
/// </summary>
public class EightBitRepliesAndVt100LevelTests
{
    private static readonly string Esc = ((char)0x1B).ToString();

    private static TerminalEmulatorBase Build() => EmulatorFactory.CreateEmulator("VT420", 80, 24, 100);

    private static void Feed(TerminalEmulatorBase emulator, string text)
        => emulator.ProcessData(Encoding.ASCII.GetBytes(text));

    // Everything the emulator sends after the given host data.
    private static byte[] Reply(TerminalEmulatorBase emulator, string query)
    {
        var sent = new List<byte>();
        emulator.DataToSend += data => sent.AddRange(data);
        Feed(emulator, query);
        return sent.ToArray();
    }

    [Fact]
    public void AfterS8C1TTheCursorPositionReportStartsWithTheByteCsi()
    {
        // CPR is CSI row ; column R. With 8-bit controls CSI is the one byte 9/11.
        var emulator = Build();
        Feed(emulator, Esc + " G");
        Assert.Equal(new byte[] { 0x9B, (byte)'1', (byte)';', (byte)'1', (byte)'R' }, Reply(emulator, Esc + "[6n"));
    }

    [Fact]
    public void WithSevenBitControlsTheReplyKeepsEscBracket()
    {
        var emulator = Build();
        Assert.Equal(new byte[] { 0x1B, (byte)'[', (byte)'1', (byte)';', (byte)'1', (byte)'R' }, Reply(emulator, Esc + "[6n"));
    }

    [Fact]
    public void DecsclWithEightBitControlsTurnsTheDeviceAttributesReplyToEightBit()
    {
        var emulator = Build();
        Feed(emulator, Esc + "[64;2\"p");
        byte[] reply = Reply(emulator, Esc + "[c");
        Assert.True(reply.Length > 1);
        Assert.Equal(0x9B, reply[0]);
        Assert.DoesNotContain((byte)0x1B, reply);
    }

    [Fact]
    public void ADcsReplyGetsTheBytesDcsAndSt()
    {
        // DECRQSS answers DCS ... ST: DCS is 9/0 and ST is 9/12 in their 8-bit form.
        var emulator = Build();
        Feed(emulator, Esc + " G");
        byte[] reply = Reply(emulator, Esc + "P$qm" + Esc + "\\");
        Assert.True(reply.Length > 2);
        Assert.Equal(0x90, reply[0]);
        Assert.Equal(0x9C, reply[reply.Length - 1]);
        Assert.DoesNotContain((byte)0x1B, reply);
    }

    [Fact]
    public void S7C1TPutsTheRepliesBackToSevenBit()
    {
        var emulator = Build();
        Feed(emulator, Esc + " G");
        Feed(emulator, Esc + " F");
        Assert.Equal(0x1B, Reply(emulator, Esc + "[6n")[0]);
    }

    [Fact]
    public void InVt100ModeS8C1TIsIgnored()
    {
        // "VT100 or VT52 mode: Same. Terminal ignores sequence." (chapter 4, S8C1T)
        var emulator = Build();
        Feed(emulator, Esc + "[61\"p");
        Feed(emulator, Esc + " G");
        Assert.False(emulator.Send8BitControls);
        Assert.Equal(0x1B, Reply(emulator, Esc + "[6n")[0]);
    }

    [Fact]
    public void Vt100ModeIsReportedToTheKeyboard()
    {
        var emulator = Build();
        Assert.False(emulator.GetActiveModes().HasFlag(TerminalModes.Vt100OperatingLevel));
        Feed(emulator, Esc + "[61\"p");
        Assert.True(emulator.GetActiveModes().HasFlag(TerminalModes.Vt100OperatingLevel));
    }

    [Theory]
    [InlineData(45)]  // Insert (Insert Here, CSI 2 ~)
    [InlineData(46)]  // Delete (Remove, CSI 3 ~)
    [InlineData(33)]  // Page Up (Prev, CSI 5 ~)
    [InlineData(34)]  // Page Down (Next, CSI 6 ~)
    [InlineData(BaseKeyboardMapper.DecFind)]
    [InlineData(BaseKeyboardMapper.DecSelect)]
    [InlineData(116)] // F5
    [InlineData(117)] // F6
    [InlineData(121)] // F10
    [InlineData(125)] // F14
    [InlineData(126)] // F15, Help
    [InlineData(127)] // F16, Do
    [InlineData(131)] // F20
    public void InVt100ModeTheEditingAndFunctionKeysSendNothing(int key)
    {
        var mapper = new VT100KeyboardMapper();
        Assert.NotNull(mapper.MapKey(key, KeyModifiers.None, TerminalModes.None));
        Assert.Null(mapper.MapKey(key, KeyModifiers.None, TerminalModes.Vt100OperatingLevel));
    }

    [Theory]
    [InlineData(122, "\x1b")] // F11 (ESC)
    [InlineData(123, "\x08")] // F12 (BS)
    [InlineData(124, "\n")]   // F13 (LF)
    public void InVt100ModeF11F12AndF13SendEscBsAndLf(int key, string expected)
    {
        var mapper = new VT100KeyboardMapper();
        Assert.Equal(expected, mapper.MapKey(key, KeyModifiers.None, TerminalModes.Vt100OperatingLevel));
    }

    [Theory]
    [InlineData(38, "\x1b[A")] // Up arrow: Table 3-3 gives it a code in every mode
    [InlineData(112, "\x1bOP")] // F1 here is PF1, a keypad key (Table 3-5)
    [InlineData(13, "\r")]
    public void InVt100ModeOtherKeysAreUnchanged(int key, string expected)
    {
        var mapper = new VT100KeyboardMapper();
        Assert.Equal(expected, mapper.MapKey(key, KeyModifiers.None, TerminalModes.Vt100OperatingLevel));
    }
}
