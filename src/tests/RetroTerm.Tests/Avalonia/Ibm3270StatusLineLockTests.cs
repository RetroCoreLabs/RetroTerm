//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;
using Avalonia.Headless.XUnit;
using RetroIO.Protocols.Tn3270;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Fonts;
using RetroTerm.Ibm3270;
using Xunit;

namespace RetroTerm.Tests.Avalonia
{
    /// <summary>
    /// Line 25 for every reason the keyboard can be locked, drawn through the real renderer, one
    /// PNG each (<c>images\rendered\ibm3270-line25-*.png</c>) to look at.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Since RetroIO 0.1.0-alpha.5 (29 November 2026) line 25 is in IBM's columns, not wc3270's:
    /// SY27-2512-6 p. 2-3, figures 2-4 to 2-12. The Do Not Enter X is at position 9 (column 8 from
    /// 0, <see cref="StatusLine3270.InputInhibitedColumn"/>) and its reason from position 11
    /// (<see cref="StatusLine3270.ReasonColumn"/>). The text holds IBM's letters (X, SYSTEM, -f)
    /// and one stand-in character per picture with no code (the clock
    /// <see cref="StatusLine3270.ClockSymbol"/>, the operator
    /// <see cref="StatusLine3270.OperatorSymbol"/>, arrows); the screen draws IBM's pictures from
    /// the 3191 ROM (GA27-2890-4 p. 2-21 and 2-22: a clock for Time, a figure between two arrows
    /// for Go Elsewhere, the figure and ">" for Too Much Data).
    /// </para>
    /// <para>
    /// Mandatory fill and mandatory entry: none of the manuals held (GA23-0059-4 p. 4-21, 4-22;
    /// GA27-2890-4 p. 2-19 to 2-23; GA23-0061-2 Appendix B; SY27-2512-6 figure 2-7) names a symbol
    /// for them. Only the Do Not Enter "X" is shown; the tests for those two are named
    /// "IsNotImplementedYet" so they go red when the reason is added. docs\PLAN.md, line 25.
    /// </para>
    /// </remarks>
    [Collection("Avalonia")]
    public class Ibm3270StatusLineLockTests
    {
        // The Do Not Enter field, positions 9 to 17 (columns 8 to 16).
        private const int FieldWidth = StatusLine3270.ReasonColumn + StatusLine3270.ReasonWidth - StatusLine3270.InputInhibitedColumn;

        // EW restore; SFE at 0 unprotected with the given validation, cursor at 1; SF at 5
        // unprotected; protected stop at 20 (as RetroIO's FieldValidationTests).
        private static Ibm3270Emulator Screen(byte validation, string display = "IBM-3278-2")
        {
            // The IBM 3191 font: these tests compare line 25 dot for dot in the ROM's 9 x 16 cell.
            // In TrueType the same dots are scaled to the system font's cell
            // (FontPerConnectionRenderTests.Line25OfA3270IsIbmsDotsInBothFonts).
            var emulator = new Ibm3270Emulator(display) { FontName = TerminalFontChoices.Ibm3191 };
            emulator.ConnectionStatusChanged(RetroTerm.Core.Protocols.ConnectionStatus.Connected);
            emulator.ProcessData(new byte[]
            {
                Command3270.EraseWrite, 0x02,
                Order3270.StartFieldExtended, 0x02, 0xC0, 0x40, 0xC1, validation,
                Order3270.InsertCursor,
                Order3270.SetBufferAddress, 0x40, 0x45, Order3270.StartField, 0x40,
                Order3270.SetBufferAddress, 0x40, 0xD4, Order3270.StartField, 0x60,
            });
            return emulator;
        }

        // The Do Not Enter field of line 25 (positions 9 to 17), trailing blanks cut, and the
        // rendered line saved; the X's column must have ink.
        private static string Message(Ibm3270Emulator emulator, string name)
        {
            emulator.Refresh();
            var text = new StringBuilder();
            for (int column = StatusLine3270.InputInhibitedColumn; column < StatusLine3270.InputInhibitedColumn + FieldWidth; column++)
            {
                text.Append(emulator.Buffer.GetCell(24, column).GetString());
            }

            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "ibm3270-line25-" + name);
            Assert.True(shot.CellHasInk(24, StatusLine3270.InputInhibitedColumn), "no ink at line 25 position 9: " + shot.SavedPath);
            return text.ToString().TrimEnd();
        }

        // Checks that a line-25 cell carries an IBM picture and that the rendered cell shows that
        // picture and nothing else: each dot must be lit exactly when the IBM 3191 ROM glyph for
        // the picture lights it, so line 25 sits where the ROM puts it.
        private static void AssertPicture(Ibm3270Emulator emulator, RenderedScreenshot shot, int column, OiaPicture picture)
        {
            // Line 25 is the row under the host's rows: row 24 on a model 2, lower on a larger screen.
            var cell = emulator.Buffer.GetCell(emulator.StatusRow, column);
            byte expectedSet = picture == OiaPicture.SystemOperator
                ? RetroTerm.Core.Terminal.Emulators.TerminalEmulatorBase.SystemOperatorSymbolCharacterSet
                : OiaPictures.CharacterSetOf(picture);
            Assert.True(expectedSet == cell.CharacterSet, "column " + column + " should be " + picture + ", its character set is " + cell.CharacterSet + "; line 25 reads [" + emulator.DrawnStatusLine + "]");

            // The expected dots: the IBM 3191 ROM glyph for the picture (Ibm3191Glyphs.PictureCode,
            // 29 November 2026), compared at each dot's centre. Dot row 0 is skipped: the rule above
            // line 25 runs along it, and no ROM glyph lights it.
            int code = picture == OiaPicture.Covered ? 0x10 : Ibm3191Glyphs.PictureCode(picture);
            Assert.True(code >= 0, picture + " has no ROM glyph");
            Ibm3191Glyph glyph = Ibm3191Glyphs.ByCode((byte)code)!;
            string wrong = Ibm3191RenderTests.CompareCell(shot, emulator.StatusRow, column, glyph, skipTopRow: true);
            Assert.True(wrong.Length == 0, picture + " at column " + column + " differs at" + wrong + " (" + shot.SavedPath + ")");
        }

        // Checks a cell draws nothing at all (dot for dot the ROM's blank, X'10').
        private static void AssertBlank(Ibm3270Emulator emulator, RenderedScreenshot shot, int column)
        {
            string wrong = Ibm3191RenderTests.CompareCell(shot, emulator.StatusRow, column, Ibm3191Glyphs.ByCode(0x10)!, skipTopRow: true);
            Assert.True(wrong.Length == 0, "column " + column + " should be blank, differs at" + wrong + " (" + shot.SavedPath + ")");
        }

        // Line 25 rendered and saved as ibm3270-line25-<name>.png.
        private static RenderedScreenshot Shot(Ibm3270Emulator emulator, string name)
        {
            emulator.Refresh();
            return RenderedScreenshot.Capture(emulator, "ibm3270-line25-" + name);
        }

        [AvaloniaFact]
        public void Line25DrawsIbmsPicturesForWaitInIbmsColumns()
        {
            // GA27-2890-4 p. 2-20 and 2-21: the boxed 4 at position 1, A over a bar at 2, the X at
            // 9 (SY27-2512-6 p. 2-4), the clock from 11. The clock is two cells (oec, display.py:
            // F4 F5); the text holds one stand-in for it.
            Ibm3270Emulator emulator = Screen(0);
            emulator.Display.Attention(Aid.Enter);
            Assert.Equal("X " + StatusLine3270.ClockSymbol, Message(emulator, "wait"));
            Assert.Equal(StatusLine3270.InputInhibitedColumn, emulator.DrawnStatusLine.IndexOf('X'));

            using RenderedScreenshot shot = Shot(emulator, "wait");
            AssertPicture(emulator, shot, StatusLine3270.ReadyColumn, OiaPicture.Ready4);
            AssertPicture(emulator, shot, StatusLine3270.OnlineColumn, OiaPicture.OnlineA);
            AssertPicture(emulator, shot, StatusLine3270.InputInhibitedColumn, OiaPicture.DoNotEnter);
            AssertPicture(emulator, shot, StatusLine3270.ReasonColumn, OiaPicture.ClockLeft);
            AssertPicture(emulator, shot, StatusLine3270.ReasonColumn + 1, OiaPicture.ClockRight);
            AssertBlank(emulator, shot, StatusLine3270.ReasonColumn + 2);
        }

        [AvaloniaFact]
        public void ProtectedIsXArrowOperatorArrow()
        {
            // GA27-2890-4 p. 2-22, Go Elsewhere; oec: F6 00 F8 DB D8. The operator is ROM X'DB'.
            Ibm3270Emulator emulator = Screen(0);
            emulator.Display.MoveCursor(20);
            Assert.False(emulator.Display.Type('x'));

            using RenderedScreenshot shot = Shot(emulator, "protected");
            AssertPicture(emulator, shot, StatusLine3270.InputInhibitedColumn, OiaPicture.DoNotEnter);
            AssertPicture(emulator, shot, StatusLine3270.ReasonColumn, OiaPicture.ArrowLeft);
            AssertPicture(emulator, shot, StatusLine3270.ReasonColumn + 1, OiaPicture.Operator);
            AssertPicture(emulator, shot, StatusLine3270.ReasonColumn + 2, OiaPicture.ArrowRight);
            Assert.Equal("X ←" + StatusLine3270.OperatorSymbol + "→", Message(emulator, "protected"));
        }

        [AvaloniaFact]
        public void OverflowIsXOperatorMoreThanAndInsertIsTheCaretAtPosition52()
        {
            // GA27-2890-4 p. 2-22, Too Much Data; oec: F6 00 DB then >.
            Ibm3270Emulator emulator = Screen(0);
            for (int i = 0; i < 4; i++)
            {
                Assert.True(emulator.Display.Type('A'));
            }

            emulator.Display.MoveCursor(1);
            emulator.Display.ToggleInsert();
            Assert.False(emulator.Display.Type('B'));

            using RenderedScreenshot shot = Shot(emulator, "overflow");
            AssertPicture(emulator, shot, StatusLine3270.InputInhibitedColumn, OiaPicture.DoNotEnter);
            AssertPicture(emulator, shot, StatusLine3270.ReasonColumn, OiaPicture.Operator);
            AssertPicture(emulator, shot, StatusLine3270.ReasonColumn + 1, OiaPicture.MoreThan);

            // Insert mode is on: the caret (p. 2-27) at position 52 on a 3278, which takes the
            // extended data stream (SY27-2512-6 figure 2-5).
            Assert.Equal(StatusLine3270.InsertSymbol, emulator.DrawnStatusLine[StatusLine3270.InsertColumnExtended]);
            AssertPicture(emulator, shot, StatusLine3270.InsertColumnExtended, OiaPicture.Insert);
            Assert.Equal("X " + StatusLine3270.OperatorSymbol + ">", Message(emulator, "overflow"));
        }

        [AvaloniaFact]
        public void WithoutTheExtendedDataStreamInsertIsAtPosition41()
        {
            // A 3180 does not announce -E (Ibm3270Emulator.TerminalTypeFor): insert among the
            // shifts and modes (SY27-2512-6 figure 2-4), position 41 in RetroIO's layout.
            Ibm3270Emulator emulator = Screen(0, "IBM-3180-2");
            emulator.Display.ToggleInsert();

            using RenderedScreenshot shot = Shot(emulator, "insert-basic");
            Assert.Equal(StatusLine3270.InsertSymbol, emulator.DrawnStatusLine[StatusLine3270.InsertColumnBasic]);
            AssertPicture(emulator, shot, StatusLine3270.InsertColumnBasic, OiaPicture.Insert);
            AssertBlank(emulator, shot, StatusLine3270.InsertColumnExtended);
        }

        [AvaloniaFact]
        public void NotConnectedShowsTheQuestionBoxTheXAndNoOnlineLetter()
        {
            // p. 2-20: ? in an outlined box. IBM turns the A off when there is no host
            // communication (SY27-2512-6 figure 2-6), so position 2 is blank; the X alone at 9.
            var emulator = new Ibm3270Emulator { FontName = TerminalFontChoices.Ibm3191 };
            using RenderedScreenshot shot = Shot(emulator, "not-connected");
            AssertPicture(emulator, shot, StatusLine3270.ReadyColumn, OiaPicture.Ready4);
            AssertBlank(emulator, shot, StatusLine3270.OnlineColumn);
            Assert.Equal(OiaPicture.None, OiaPictures.FromCharacterSet(emulator.Buffer.GetCell(24, StatusLine3270.OnlineColumn).CharacterSet));
            AssertPicture(emulator, shot, StatusLine3270.BoxColumn, OiaPicture.Unowned);
            AssertPicture(emulator, shot, StatusLine3270.InputInhibitedColumn, OiaPicture.DoNotEnter);
            AssertBlank(emulator, shot, StatusLine3270.ReasonColumn);
        }

        [AvaloniaFact]
        public void WhileTheSscpOwnsTheScreenColumnTwoDrawsTheSystemOperatorSymbol()
        {
            // GA23-0061-2 p. 5-35 and Appendix B p. B-2: the System Operator symbol, a stick
            // figure in a box, in column 3 (from 1) while the SSCP-LU session owns the screen.
            Ibm3270Emulator emulator = Screen(0);
            emulator.Tn3270EChanged(true, "TCP00034", bindImage: true, sysReq: true, responses: false);
            emulator.Tn3270EHostMessageReceived(RetroTerm.Core.Protocols.Tn3270EHostMessage.SscpLuData, new byte[] { 0xC9, 0xD2, 0xD1 });

            var cell = emulator.Buffer.GetCell(24, StatusLine3270.BoxColumn);
            Assert.Equal(RetroTerm.Core.Terminal.Emulators.TerminalEmulatorBase.SystemOperatorSymbolCharacterSet, cell.CharacterSet);
            Assert.Equal(StatusLine3270.SystemOperatorSymbol.ToString(), cell.GetString());

            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "ibm3270-line25-system-operator");
            Assert.True(shot.CellHasInk(24, StatusLine3270.BoxColumn), "no ink at line 25 column 2: " + shot.SavedPath);

            // Dot for dot the outline drawing (GA23-0061-2 p. B-2; Ronny's 9 x 16 pattern).
            AssertPicture(emulator, shot, StatusLine3270.BoxColumn, OiaPicture.SystemOperator);

            // And the boxed 4 and the B beside it, in the same picture: all three from the ROM,
            // each where the ROM puts its dots (29 November 2026).
            AssertPicture(emulator, shot, StatusLine3270.ReadyColumn, OiaPicture.Ready4);
            AssertPicture(emulator, shot, StatusLine3270.OnlineColumn, OiaPicture.OnlineB);

            // Ronny, 28 November 2026: the same white as the other line-25 symbols. Every lit
            // pixel of the symbol is full white - no grey edges from half-pixel or slanted lines.
            int x0 = (int)Math.Ceiling(StatusLine3270.BoxColumn * shot.CellWidth);
            int x1 = (int)Math.Floor((StatusLine3270.BoxColumn + 1) * shot.CellWidth);
            // From two pixels down: the grey rule above line 25 runs along the top of the cell
            // and is not part of the symbol (the old drawing started its box a pixel lower, over
            // the rule, which is why this was not needed before 28 November 2026).
            int y0 = (int)Math.Ceiling(24 * shot.CellHeight) + 2;
            int y1 = (int)Math.Floor(25 * shot.CellHeight);
            int grey = 0;
            int white = 0;
            for (int y = y0; y < y1; y++)
            {
                for (int x = x0; x < x1; x++)
                {
                    var p = shot.PixelAt(x, y);
                    int level = Math.Min(p.Red, Math.Min(p.Green, p.Blue));
                    if (level >= 240)
                    {
                        white++;
                    }
                    else if (level > 40)
                    {
                        grey++;
                    }
                }
            }

            Assert.True(white > 0, "the System Operator symbol has no white pixels: " + shot.SavedPath);
            Assert.True(grey == 0, grey + " grey pixels in the System Operator symbol, not the full white: " + shot.SavedPath);

            // 3270 data takes the screen back: My Job, the reverse-video box, again.
            emulator.ProcessData(new byte[] { Command3270.Write, 0x02 });
            Assert.NotEqual(RetroTerm.Core.Terminal.Emulators.TerminalEmulatorBase.SystemOperatorSymbolCharacterSet,
                emulator.Buffer.GetCell(24, StatusLine3270.BoxColumn).CharacterSet);
        }

        [AvaloniaFact]
        public void TheLuNameIsNotOnLine25TheCursorIsAtItsEndAndBothAreInTheWindowStatusText()
        {
            // IBM's line 25 has neither (SY27-2512-6 p. 2-3); RetroTerm's own status bar shows both
            // (IWindowStatusTerminal). The cursor position is ALSO at the right end of line 25, as
            // x3270 draws it (Ronny, 30 November 2026, for screenshots and films). The cursor is at
            // address 1: row 1, column 2, from 1.
            Ibm3270Emulator emulator = Screen(0);
            emulator.Tn3270EChanged(true, "TCP00034", bindImage: true, sysReq: true, responses: false);

            Assert.DoesNotContain("TCP00034", emulator.DrawnStatusLine, StringComparison.Ordinal);
            Assert.EndsWith("001/002", emulator.DrawnStatusLine, StringComparison.Ordinal);
            Assert.Equal("LU TCP00034 | 001/002", emulator.WindowStatusText);

            emulator.Display.MoveCursor(85);
            emulator.Refresh();
            Assert.Equal("LU TCP00034 | 002/006", emulator.WindowStatusText);

            emulator.Tn3270EChanged(false, null, bindImage: false, sysReq: false, responses: false);
            Assert.Equal("002/006", emulator.WindowStatusText);
        }

        [AvaloniaFact]
        public void EnterShowsXAndTheClock()
        {
            Ibm3270Emulator emulator = Screen(0);
            emulator.Display.Attention(Aid.Enter);

            Assert.Equal(KeyboardLock.WaitingForHost, emulator.Display.Lock);
            Assert.Equal("X " + StatusLine3270.ClockSymbol, Message(emulator, "wait"));
        }

        [AvaloniaFact]
        public void AWriteWithoutRestoreAfterEnterShowsXSystem()
        {
            Ibm3270Emulator emulator = Screen(0);
            emulator.Display.Attention(Aid.Enter);
            emulator.ProcessData(new byte[] { Command3270.Write, Wcc.ResetMdt });

            Assert.Equal(KeyboardLock.SystemLock, emulator.Display.Lock);
            Assert.Equal("X SYSTEM", Message(emulator, "system"));
        }

        [AvaloniaFact]
        public void TypingOnAProtectedPositionShowsGoElsewhere()
        {
            Ibm3270Emulator emulator = Screen(0);
            emulator.Display.MoveCursor(20);
            Assert.False(emulator.Display.Type('x'));

            Assert.Equal(KeyboardLock.OperatorError, emulator.Display.Lock);
            Assert.Equal("X ←" + StatusLine3270.OperatorSymbol + "→", Message(emulator, "protected"));
        }

        [AvaloniaFact]
        public void InsertIntoAFullFieldShowsMoreThan()
        {
            Ibm3270Emulator emulator = Screen(0);
            for (int i = 0; i < 4; i++)
            {
                Assert.True(emulator.Display.Type('A'));
            }

            emulator.Display.MoveCursor(1);
            emulator.Display.ToggleInsert();
            Assert.False(emulator.Display.Type('B'));

            Assert.Equal(KeyboardLock.TooMuchData, emulator.Display.Lock);
            Assert.Equal("X " + StatusLine3270.OperatorSymbol + ">", Message(emulator, "overflow"));
        }

        [AvaloniaFact]
        public void ARefusedFunctionShowsXMinusF()
        {
            Ibm3270Emulator emulator = Screen(0);
            emulator.Display.RefuseFunction();

            Assert.Equal(KeyboardLock.MinusFunction, emulator.Display.Lock);
            Assert.Equal("X -f", Message(emulator, "minus-function"));
        }

        [AvaloniaFact]
        public void TheMandatoryFillReasonSymbolIsNotImplementedYet()
        {
            Ibm3270Emulator emulator = Screen(FieldValidation.MandatoryFill);
            Assert.True(emulator.Display.Type('A'));
            emulator.Display.Tab();

            Assert.Equal(KeyboardLock.MandatoryFill, emulator.Display.Lock);
            Assert.Equal("X", Message(emulator, "mandatory-fill"));
        }

        [AvaloniaFact]
        public void TheMandatoryEntryReasonSymbolIsNotImplementedYet()
        {
            Ibm3270Emulator emulator = Screen(FieldValidation.MandatoryEntry);
            Assert.False(emulator.Display.Attention(Aid.Enter));

            Assert.Equal(KeyboardLock.MandatoryEntry, emulator.Display.Lock);
            Assert.Equal("X", Message(emulator, "mandatory-entry"));
        }
    }
}
