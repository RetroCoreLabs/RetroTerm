//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;
using RetroTerm.Core.Clipboard;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Selection;
using RetroTerm.Core.Terminal.Emulators;
using Xunit;

namespace RetroTerm.Tests.Clipboard;

/// <summary>
/// What a mouse selection puts on the clipboard, through the same two objects the terminal
/// window uses (TerminalCanvas.HandleCopy: SelectionManager.GetSelectedText, then
/// ClipboardManager.Copy), with the exact string handed to the clipboard read back.
/// </summary>
/// <remarks>
/// Ronny, 30 November 2026: copying selected text must give the characters the screen shows,
/// for every terminal and character set, with Windows line ends.
/// </remarks>
public class CopiedSelectionTextTests
{
    private sealed class RecordingClipboard : IClipboardService
    {
        public string? Text { get; private set; }

        public string? GetText() => Text;

        public void SetText(string text) => Text = text;

        public bool ContainsText() => Text != null;
    }

    // Selects from (row, column) to (row, column) as a mouse drag does, and copies.
    private static string Copy(TerminalEmulatorBase emulator, int fromRow, int fromColumn, int toRow, int toColumn)
    {
        var selection = new SelectionManager(emulator.Buffer);
        selection.StartSelection(fromRow, fromColumn);
        selection.ExtendSelection(toRow, toColumn);
        var clipboard = new RecordingClipboard();
        new ClipboardManager(clipboard).Copy(selection.GetSelectedText());
        return clipboard.Text ?? string.Empty;
    }

    private static TerminalEmulatorBase Create(string terminal) =>
        (TerminalEmulatorBase)EmulatorFactory.CreateEmulator(terminal, 80, 25);

    private static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);

    [Theory]
    [InlineData("TDV2200")]
    [InlineData("TDV2215")]
    public void TdvBoxDrawingCopiesAsBoxDrawing(string terminal)
    {
        // LS2 (ESC n) locks character set 2.
        var emulator = Create(terminal);
        emulator.ProcessData(Bytes("\u001bng``i"));
        Assert.Equal("┌──┐", Copy(emulator, 0, 0, 0, 3));
    }

    [Fact]
    public void Tdv2200GreekAndMathsCopyAsGreekAndMaths()
    {
        // TDV 2200 set 2: ! a, " b, ( th, : Omega, S square root, X infinity.
        var emulator = Create("TDV2200");
        emulator.ProcessData(Bytes("\u001bn!\"(:SX"));
        Assert.Equal("αβθΩ√∞", Copy(emulator, 0, 0, 0, 5));
    }

    [Fact]
    public void Tdv2200AccentSetCopiesAsAccentedLetters()
    {
        // TDV 2200 font number 3 (LS3, ESC o): @ A-grave, A A-acute, j o-acute.
        var emulator = Create("TDV2200");
        emulator.ProcessData(Bytes("\u001bo@Aj"));
        Assert.Equal("ÀÁó", Copy(emulator, 0, 0, 0, 2));
    }

    [Fact]
    public void Tdv2215SubscriptsAndMosaicsCopyAsUnicode()
    {
        // SS3 (ESC O) then 0x02: raised two. SS2 (ESC N) then 0x5F: full block, 0x35: left column.
        var emulator = Create("TDV2215");
        emulator.ProcessData(Bytes("\u001bO\u0002\u001bN_\u001bN5"));
        Assert.Equal("²█▌", Copy(emulator, 0, 0, 0, 2));
    }

    [Theory]
    [InlineData("TDV2200")]
    [InlineData("TDV2215")]
    public void TdvNorwegianCopiesAsNorwegian(string terminal)
    {
        var emulator = Create(terminal);
        ((RetroTerm.Core.Terminal.Emulators.TDV.TDVEmulatorBase)emulator).CharacterSetVariant = 1;
        emulator.ProcessData(Bytes("[\\]{|}"));
        Assert.Equal("ÆØÅæøå", Copy(emulator, 0, 0, 0, 5));
    }

    [Fact]
    public void ATdvPictureWithNoUnicodeCopiesAsTheReplacementCharacter()
    {
        // TDV 2200 set 2 E is a bar rising from the bottom; no Unicode character draws it. It
        // copies as U+FFFD, never as a private-use code another program would show as anything.
        var emulator = Create("TDV2200");
        emulator.ProcessData(Bytes("\u001bnE"));
        // A selection must cover two cells to be one; the blank after the picture is not copied.
        Assert.Equal("�", Copy(emulator, 0, 0, 0, 1));
    }

    [Fact]
    public void VtSpecialGraphicsCopiesAsBoxDrawing()
    {
        // ESC ( 0 designates DEC Special Graphics into G0.
        var emulator = Create("VT100");
        emulator.ProcessData(Bytes("\u001b(0lqqk\u001b(B"));
        Assert.Equal("┌──┐", Copy(emulator, 0, 0, 0, 3));
    }

    [Fact]
    public void AWideCharacterCopiesOnceWithNoSpaceAfterIt()
    {
        var emulator = Create("VT100");
        emulator.ProcessData(Encoding.UTF8.GetBytes("a漢字b"));
        Assert.Equal("a漢字b", Copy(emulator, 0, 0, 0, 5));
    }

    [Fact]
    public void ACombinedCharacterCopiesWithItsMark()
    {
        var emulator = Create("VT100");
        // The emulator composes e + combining acute into the one character the screen shows.
        emulator.ProcessData(Encoding.UTF8.GetBytes("éx"));
        Assert.Equal("éx", Copy(emulator, 0, 0, 0, 1));
    }

    [Fact]
    public void LinesEndInCrLfAndTrailingBlanksAreNotCopied()
    {
        var emulator = Create("VT100");
        emulator.ProcessData(Bytes("one\r\ntwo\r\n"));
        Assert.Equal("one\r\ntwo", Copy(emulator, 0, 0, 1, 79));
    }

    [Fact]
    public void Ibm3270TextCopiesAsText()
    {
        var emulator = new RetroTerm.Ibm3270.Ibm3270Emulator(2);
        emulator.ConnectionStatusChanged(RetroTerm.Core.Protocols.ConnectionStatus.Connected);

        // Erase/Write, then "HELLO" in EBCDIC at address 0.
        emulator.ProcessData(new byte[] { 0xF5, 0xC2, 0xC8, 0xC5, 0xD3, 0xD3, 0xD6 });
        Assert.Equal("HELLO", Copy(emulator, 0, 0, 0, 4));
    }

    [Fact]
    public void Ibm3270AplCopiesAsAplCharacters()
    {
        var emulator = new RetroTerm.Ibm3270.Ibm3270Emulator(2);
        emulator.ConnectionStatusChanged(RetroTerm.Core.Protocols.ConnectionStatus.Connected);

        // Erase/Write, then Graphic Escape + X'AF' (code page 310: APL ∘? read back below) and
        // Graphic Escape + X'C1' (APL alpha? read back below). The test pins only that no
        // private-use character reaches the clipboard.
        emulator.ProcessData(new byte[] { 0xF5, 0xC2, 0x08, 0xAF, 0x08, 0xC1 });
        string copied = Copy(emulator, 0, 0, 0, 1);
        Assert.Equal(2, copied.Length);
        for (int i = 0; i < copied.Length; i++)
        {
            Assert.False(copied[i] >= '' && copied[i] <= '', "private-use U+" + ((int)copied[i]).ToString("X4", System.Globalization.CultureInfo.InvariantCulture));
        }
    }

    [Fact]
    public void Ibm3270Line25CopiesWithoutPrivateUseCharacters()
    {
        var emulator = new RetroTerm.Ibm3270.Ibm3270Emulator(2);
        emulator.ConnectionStatusChanged(RetroTerm.Core.Protocols.ConnectionStatus.Connected);
        string copied = Copy(emulator, emulator.StatusRow, 0, emulator.StatusRow, 79);
        for (int i = 0; i < copied.Length; i++)
        {
            Assert.False(copied[i] >= '' && copied[i] <= '', "private-use U+" + ((int)copied[i]).ToString("X4", System.Globalization.CultureInfo.InvariantCulture) + " in: " + copied);
        }
    }
}
