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
    /// The words are wc3270's (x3270 source, wc3270\screen.c and Common\vstatus.c), the oracle
    /// named for line 25: "X Wait", "X SYSTEM", "X Protected", "X Overflow", "X -f". The IBM
    /// operator guide draws pictures for the same states (GA27-2890-4 p. 2-21 and 2-22: a clock
    /// for Time, a figure between two arrows for Go Elsewhere, the figure and ">" for Too Much
    /// Data), which x3270's own graphic front end draws with its 3270 font (x3270\status.c).
    /// </para>
    /// <para>
    /// Mandatory fill and mandatory entry: none of the manuals held (GA23-0059-4 p. 4-21, 4-22;
    /// GA27-2890-4 p. 2-19 to 2-23; GA23-0061-2 Appendix B) names a symbol for them, and x3270 has
    /// no such fields. Only the Do Not Enter "X" is shown; the tests for those two are named
    /// "IsNotImplementedYet" so they go red when the reason is added. docs\PLAN.md, line 25.
    /// </para>
    /// </remarks>
    [Collection("Avalonia")]
    public class Ibm3270StatusLineLockTests
    {
        // EW restore; SFE at 0 unprotected with the given validation, cursor at 1; SF at 5
        // unprotected; protected stop at 20 (as RetroIO's FieldValidationTests).
        private static Ibm3270Emulator Screen(byte validation)
        {
            var emulator = new Ibm3270Emulator();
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

        // The message area of line 25 (wc3270: column 7, 35 wide), trailing blanks cut, and the
        // rendered line saved; the first message column must have ink.
        private static string Message(Ibm3270Emulator emulator, string name)
        {
            emulator.Refresh();
            var text = new StringBuilder();
            for (int column = StatusLine3270.MessageColumn; column < StatusLine3270.MessageColumn + StatusLine3270.MessageWidth; column++)
            {
                text.Append(emulator.Buffer.GetCell(24, column).GetString());
            }

            using RenderedScreenshot shot = RenderedScreenshot.Capture(emulator, "ibm3270-line25-" + name);
            Assert.True(shot.CellHasInk(24, StatusLine3270.MessageColumn), "no ink at line 25 column 7: " + shot.SavedPath);
            return text.ToString().TrimEnd();
        }

        // Checks that a line-25 cell carries an IBM picture and that the rendered cell shows that
        // picture's dots and nothing else: each pixel must be lit exactly when a lit dot of the
        // 9 x 16 pattern falls on it (the rule of OiaPictures.PixelsOfDot, worked out again here).
        // The top two pixel rows are skipped: the rule above line 25 runs along them.
        private static void AssertPicture(Ibm3270Emulator emulator, RenderedScreenshot shot, int column, OiaPicture picture)
        {
            var cell = emulator.Buffer.GetCell(24, column);
            byte expectedSet = picture == OiaPicture.SystemOperator
                ? RetroTerm.Core.Terminal.Emulators.TerminalEmulatorBase.SystemOperatorSymbolCharacterSet
                : OiaPictures.CharacterSetOf(picture);
            Assert.True(expectedSet == cell.CharacterSet, "column " + column + " should be " + picture + ", its character set is " + cell.CharacterSet);

            ReadOnlySpan<string> rows = OiaPictures.RowsOf(picture);
            double left = Math.Round(column * shot.CellWidth);
            double top = Math.Round(24 * shot.CellHeight);
            int width = (int)(Math.Round((column + 1) * shot.CellWidth) - left);
            int height = (int)(Math.Round(25 * shot.CellHeight) - top);
            // The expected pixels, worked out here on their own: a pixel shows the dot its centre
            // falls in; a dot no pixel centre falls in (the cell is narrower than 9) lights the
            // pixel under its own centre.
            var expected = new bool[height, width];
            for (int r = 0; r < OiaPictures.Height; r++)
            {
                for (int c = 0; c < OiaPictures.Width; c++)
                {
                    if (rows.Length == 0 || rows[r][c] != '#')
                    {
                        continue;
                    }

                    bool any = false;
                    for (int py = 0; py < height; py++)
                    {
                        for (int px = 0; px < width; px++)
                        {
                            if ((int)Math.Floor((py + 0.5) * OiaPictures.Height / height) == r
                                && (int)Math.Floor((px + 0.5) * OiaPictures.Width / width) == c)
                            {
                                expected[py, px] = true;
                                any = true;
                            }
                        }
                    }

                    if (!any)
                    {
                        int ey = (int)Math.Floor((r + 0.5) * height / OiaPictures.Height);
                        int ex = (int)Math.Floor((c + 0.5) * width / OiaPictures.Width);
                        bool rowHasCentre = false;
                        for (int py = 0; py < height; py++)
                        {
                            if ((int)Math.Floor((py + 0.5) * OiaPictures.Height / height) == r)
                            {
                                expected[py, ex] = true;
                                rowHasCentre = true;
                            }
                        }

                        if (!rowHasCentre)
                        {
                            expected[ey, ex] = true;
                        }
                    }
                }
            }

            var wrong = new StringBuilder();
            for (int py = 2; py < height; py++)
            {
                for (int px = 0; px < width; px++)
                {
                    var p = shot.PixelAt((int)left + px, (int)top + py);
                    bool lit = Math.Min(p.Red, Math.Min(p.Green, p.Blue)) >= 200;
                    if (lit != expected[py, px])
                    {
                        wrong.Append(' ').Append(px).Append(',').Append(py).Append(lit ? "+" : "-");
                    }
                }
            }
            Assert.True(wrong.Length == 0, picture + " at column " + column + " differs at" + wrong + " (" + shot.SavedPath + ")");
        }

        // Line 25 rendered and saved as ibm3270-line25-<name>.png.
        private static RenderedScreenshot Shot(Ibm3270Emulator emulator, string name)
        {
            emulator.Refresh();
            return RenderedScreenshot.Capture(emulator, "ibm3270-line25-" + name);
        }

        [AvaloniaFact]
        public void Line25DrawsIbmsPicturesForWaitWhileTheWordsStayReadable()
        {
            // GA27-2890-4 p. 2-20 and 2-21: the boxed 4, A over a bar, then X and the clock. The
            // clock is two cells (oec, display.py: F4 F5). The words read back unchanged.
            Ibm3270Emulator emulator = Screen(0);
            emulator.Display.Attention(Aid.Enter);
            Assert.Equal("X Wait", Message(emulator, "wait"));
            Assert.Contains("X Wait", emulator.DrawnStatusLine, StringComparison.Ordinal);

            using RenderedScreenshot shot = Shot(emulator, "wait");
            AssertPicture(emulator, shot, StatusLine3270.ReadyColumn, OiaPicture.Ready4);
            AssertPicture(emulator, shot, StatusLine3270.OnlineColumn, OiaPicture.OnlineA);
            AssertPicture(emulator, shot, 7, OiaPicture.DoNotEnter);
            AssertPicture(emulator, shot, 9, OiaPicture.ClockLeft);
            AssertPicture(emulator, shot, 10, OiaPicture.ClockRight);
            AssertPicture(emulator, shot, 11, OiaPicture.Covered);
        }

        [AvaloniaFact]
        public void ProtectedIsXArrowOperatorArrow()
        {
            // GA27-2890-4 p. 2-22, Go Elsewhere; oec: F6 00 F8 DB D8.
            Ibm3270Emulator emulator = Screen(0);
            emulator.Display.MoveCursor(20);
            Assert.False(emulator.Display.Type('x'));

            using RenderedScreenshot shot = Shot(emulator, "protected");
            AssertPicture(emulator, shot, 7, OiaPicture.DoNotEnter);
            AssertPicture(emulator, shot, 9, OiaPicture.ArrowLeft);
            AssertPicture(emulator, shot, 10, OiaPicture.Operator);
            AssertPicture(emulator, shot, 11, OiaPicture.ArrowRight);
            Assert.Equal("X Protected", Message(emulator, "protected"));
        }

        [AvaloniaFact]
        public void OverflowIsXOperatorMoreThan()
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
            AssertPicture(emulator, shot, 7, OiaPicture.DoNotEnter);
            AssertPicture(emulator, shot, 9, OiaPicture.Operator);
            AssertPicture(emulator, shot, 10, OiaPicture.MoreThan);

            // Insert mode is on: the caret (p. 2-27) where StatusLine3270 puts its I.
            AssertPicture(emulator, shot, 80 - 1 - 36 + 5, OiaPicture.Insert);
            Assert.Equal("X Overflow", Message(emulator, "overflow"));
        }

        [AvaloniaFact]
        public void NotConnectedShowsTheQuestionBoxAndTheX()
        {
            // p. 2-20: ? in an outlined box. "Not Connected" has no 3278 picture and stays text.
            var emulator = new Ibm3270Emulator();
            using RenderedScreenshot shot = Shot(emulator, "not-connected");
            AssertPicture(emulator, shot, StatusLine3270.BoxColumn, OiaPicture.Unowned);
            AssertPicture(emulator, shot, 7, OiaPicture.DoNotEnter);
            Assert.True(shot.CellHasInk(24, 9), "the words Not Connected are gone: " + shot.SavedPath);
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
        public void EnterShowsXWait()
        {
            Ibm3270Emulator emulator = Screen(0);
            emulator.Display.Attention(Aid.Enter);

            Assert.Equal(KeyboardLock.WaitingForHost, emulator.Display.Lock);
            Assert.Equal("X Wait", Message(emulator, "wait"));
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
        public void TypingOnAProtectedPositionShowsXProtected()
        {
            Ibm3270Emulator emulator = Screen(0);
            emulator.Display.MoveCursor(20);
            Assert.False(emulator.Display.Type('x'));

            Assert.Equal(KeyboardLock.OperatorError, emulator.Display.Lock);
            Assert.Equal("X Protected", Message(emulator, "protected"));
        }

        [AvaloniaFact]
        public void InsertIntoAFullFieldShowsXOverflow()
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
            Assert.Equal("X Overflow", Message(emulator, "overflow"));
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
