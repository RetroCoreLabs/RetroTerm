//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

using RetroTerm.Core.Protocols;
using RetroTerm.Ibm3270;

using Xunit;
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The 3287's SCS printing (TN3270E SCS-DATA), against GA23-0061-2 pp. 2-25 to 2-30, the only
    /// SCS source held. EBCDIC (code page 037): A C1, B C2, C C3, H C8, I C9, blank 40.
    /// </summary>
    public class Printer3287ScsTests
    {
        private static (Printer3287 Printer, List<string> Errors) Create()
        {
            var printer = new Printer3287();
            var errors = new List<string>();
            printer.ProtocolError += errors.Add;
            return (printer, errors);
        }

        private static string[] Lines(PrintJob job, int page)
        {
            IReadOnlyList<string> lines = job.Page(page);
            string[] all = new string[lines.Count];
            for (int i = 0; i < lines.Count; i++)
            {
                all[i] = lines[i];
            }

            return all;
        }

        private static byte[] Hex(string hex) => Convert.FromHexString(hex.Replace(" ", string.Empty, StringComparison.Ordinal));

        [Fact]
        public void TheCodePage310DoubleBarsPrintAsTheBoxCharacters()
        {
            var (p, errors) = Create();

            // "A", GE X'81', GE X'82', "B", NL: the double bars as ║ and ═ (docs\BUGS.md B24,
            // closed 30 November 2026), where they used to print as blanks.
            p.ProcessScs(Hex("C1 08 81 08 82 C2 15"));

            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "A║═B" }, Lines(job, 0));
            Assert.Empty(errors);
        }

        [Fact]
        public void NewLineEndsALineAndCarriageReturnPrintsOverIt()
        {
            var (p, errors) = Create();

            // "AB" NL, then "C" CR, blank, "B": CR returns to the left margin, the blank over the
            // C leaves it (as the 3270 printout does with CR), and B goes into column 2.
            p.ProcessScs(Hex("C1 C2 15 C3 0D 40 C2 15"));

            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "AB", "CB" }, Lines(job, 0));
            Assert.Equal(HostRecordOutcome.Applied, p.LastOutcome);
            Assert.Empty(errors);
        }

        [Fact]
        public void LineFeedKeepsTheColumnAndBackSpaceStopsAtColumnOne()
        {
            var (p, errors) = Create();

            // "A" LF "B": LF "moves the print position vertically down" and leaves the column, so
            // B prints in column 2. BS BS BS "C" from column 3: two steps back to column 1, the
            // third "is inoperative".
            p.ProcessScs(Hex("C1 25 C2 16 16 16 C3 15"));

            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "A", "CB" }, Lines(job, 0));
            Assert.Empty(errors);
        }

        [Fact]
        public void HorizontalTabGoesToTheStopsSetByShfAndIsASpaceWithoutOne()
        {
            var (p, errors) = Create();

            // SHF count 5: MPP 40, LM 1, RM 40, one stop at 10 (p. 2-26). "A" HT "B" HT "C": the
            // second tab has no stop to its right, so it is a space.
            p.ProcessScs(Hex("2B C1 05 28 01 28 0A C1 05 C2 05 C3 15"));

            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "A        B C" }, Lines(job, 0));
            Assert.Equal(40, p.ScsMaximumPosition);
            Assert.Empty(errors);
        }

        [Fact]
        public void PastTheMaximumPrintPositionTheNextLineStarts()
        {
            var (p, _) = Create();

            // SHF MPP 3, then "ABCA": the fourth character goes to the next line.
            p.ProcessScs(Hex("2B C1 03 03 01 C1 C2 C3 C1 15"));

            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "ABC", "A" }, Lines(job, 0));
        }

        [Fact]
        public void WithoutAFormLengthFormFeedIsANewLine()
        {
            var (p, errors) = Create();

            // The 3287's MPL defaults to 1, and then "the print position moves to the left margin
            // of the next line" (p. 2-26).
            p.ProcessScs(Hex("C1 0C C2 15"));

            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(1, job.PageCount);
            Assert.Equal(new[] { "A", "B" }, Lines(job, 0));
            Assert.Empty(errors);
        }

        [Fact]
        public void WithAFormLengthFormFeedStartsAPageAtTheTopMargin()
        {
            var (p, errors) = Create();

            // SVF count 4: MPL 10, TM 3, BM 10 (p. 2-28). FF: the next page, lines 1 and 2 blank.
            p.ProcessScs(Hex("2B C2 04 0A 03 0A C1 0C C2 15"));

            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(2, job.PageCount);
            Assert.Equal(new[] { "A" }, Lines(job, 0));
            Assert.Equal(new[] { string.Empty, string.Empty, "B" }, Lines(job, 1));
            Assert.Empty(errors);
        }

        [Fact]
        public void PassingTheBottomMarginSkipsToANewPage()
        {
            var (p, _) = Create();

            // MPL 3, TM 1, BM 2: the third New Line passes line 2.
            p.ProcessScs(Hex("2B C2 04 03 01 02 C1 15 C2 15 C3 15"));

            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "A", "B" }, Lines(job, 0));
            Assert.Equal(new[] { "C" }, Lines(job, 1));
        }

        [Fact]
        public void TransparentDataIsNotScannedAndControlBytesPrintAsHyphens()
        {
            var (p, errors) = Create();

            // TRN length 3: "A", X'15' (would be NL), "B". Not scanned: the 15 is an invalid
            // graphic, printed as a hyphen (p. 2-29).
            p.ProcessScs(Hex("35 03 C1 15 C2 15"));

            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "A-B" }, Lines(job, 0));
            Assert.Empty(errors);
        }

        [Fact]
        public void AnUnknownCodeIsReportedRejectedAndStopsTheRecord()
        {
            var (p, errors) = Create();

            // X'07' is not in the list on p. 2-25.
            p.ProcessScs(Hex("C1 07 C2 15"));

            Assert.Single(errors);
            Assert.Contains("X'07'", errors[0], StringComparison.Ordinal);
            Assert.Equal(HostRecordOutcome.CommandReject, p.LastOutcome);
            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "A" }, Lines(job, 0));
        }

        [Fact]
        public void ADensityThe3287DoesNotHaveIsAParameterError()
        {
            var (p, errors) = Create();

            // SLD 18 points (4 lpi) is "3289 only"; 9 points is 8 lpi (p. 2-27).
            p.ProcessScs(Hex("2B C6 02 09"));
            Assert.Equal(8, p.ScsLinesPerInch);
            Assert.Equal(HostRecordOutcome.Applied, p.LastOutcome);

            p.ProcessScs(Hex("2B C6 02 12"));
            Assert.Equal(HostRecordOutcome.OperationCheck, p.LastOutcome);
            Assert.Equal(8, p.ScsLinesPerInch);
            Assert.Single(errors);
        }

        /// <summary>
        /// A control the printer recognises but does not carry out takes the default action IBM's
        /// SNA LU SCS chapter gives it in Figure 1-3, p. 155 (docs\spec\IBM3270\SCS.md): "A", the
        /// control, "B", NL.
        /// </summary>
        [Theory]
        [InlineData("00", "AB")]         // NUL: no-op ("treated as a no-op", p. 135)
        [InlineData("09", "AB")]         // SPS: no-op
        [InlineData("38", "AB")]         // SBS: no-op
        [InlineData("11", "AB")]         // DC1: no-op
        [InlineData("12", "AB")]         // DC2: no-op
        [InlineData("13", "AB")]         // DC3: no-op
        [InlineData("3C", "AB")]         // DC4: no-op
        [InlineData("1A", "AB")]         // UBS: no-op
        [InlineData("1B", "AB")]         // CU1: no-op
        [InlineData("3B", "AB")]         // CU3: no-op
        [InlineData("23", "AB")]         // WUS: no-op
        [InlineData("2F", "AB")]         // BEL: no-op
        [InlineData("17 C1 05", "AB")]   // POC indicator 5 on: no-op, all three bytes decoded
        [InlineData("34 C0 05", "AB")]   // PP: no-op, all three bytes decoded
        [InlineData("2B C8 03 40 01", "AB")] // SGEA: no-op, decoded by its count
        [InlineData("2B D1 02 C7", "AB")]    // SCI or STT: no-op, decoded by its count
        [InlineData("06", "A|B")]        // RNL: new line
        [InlineData("33", "A|B")]        // IR: required new line
        [InlineData("1C", "A|B")]        // IFS: new line
        [InlineData("1D", "A|B")]        // IGS: new line
        [InlineData("3A", "A|B")]        // RFF: form feed; no MPL set, so the next line (p. 133)
        [InlineData("1F", "A B")]        // IUS: space
        [InlineData("3F", "A B")]        // SUB: space
        [InlineData("39", "A B")]        // IT: tab; no tab stop to the right, so a space
        [InlineData("36", "B")]          // EBS: backspace, so B prints over A
        public void AControlWithADefaultTakesIt(string control, string printed)
        {
            var (p, errors) = Create();

            p.ProcessScs(Hex("C1 " + control + " C2 15"));

            Assert.Empty(errors);
            Assert.Equal(HostRecordOutcome.Applied, p.LastOutcome);
            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(printed.Split('|'), Lines(job, 0));
        }

        /// <summary>
        /// Controls Figure 1-3 gives no default that is a no-op, a new line or a space stay
        /// refused: RPT and SW (default "bell"), SO and SI (not in the figure).
        /// </summary>
        [Theory]
        [InlineData("0A")]
        [InlineData("2A")]
        [InlineData("0E")]
        [InlineData("0F")]
        public void AControlWithNoUsableDefaultIsStillRefused(string control)
        {
            var (p, errors) = Create();

            p.ProcessScs(Hex("C1 " + control + " C2 15"));

            Assert.Single(errors);
            Assert.Equal(HostRecordOutcome.CommandReject, p.LastOutcome);
        }

        /// <summary>
        /// X'04' starts five controls (SNA LU SCS chapter p. 130). VCS is a line feed on a 3287;
        /// SLP and SRP (default "left platen", one platen here) and SME 04 60 to 04 63 (default
        /// "no-op") print nothing and move nothing. Until 30 November 2026 every one was a line feed.
        /// </summary>
        [Fact]
        public void OnlyVerticalChannelSelectAfterX04IsALineFeed()
        {
            var (p, errors) = Create();

            p.ProcessScs(Hex("C1 04 C1 C2 04 C2 C3 04 60 C8 04 63 C9 04 81 C1 15"));

            Assert.Empty(errors);
            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "ABCHI", "     A" }, Lines(job, 0));
        }

        /// <summary>
        /// SSR, X'04 50', reads a magnetic stripe and has no default in Figure 1-3, so it is refused.
        /// </summary>
        [Fact]
        public void SecureStringIdReaderIsRefused()
        {
            var (p, errors) = Create();

            p.ProcessScs(Hex("C1 04 50 C2 15"));

            Assert.Single(errors);
            Assert.Contains("X'0450'", errors[0], StringComparison.Ordinal);
            Assert.Equal(HostRecordOutcome.CommandReject, p.LastOutcome);
            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "A" }, Lines(job, 0));
        }

        /// <summary>
        /// ESP, X'E1', the expanded space, prints as a normal space on this fixed-pitch printer
        /// (pp. 150-151; Figure 1-3, p. 155).
        /// </summary>
        [Fact]
        public void AnExpandedSpacePrintsAsASpace()
        {
            var (p, errors) = Create();

            // ESP, X'E1': Figure 1-3 (p. 155) default "space"; on code page 037 X'E1' is not one.
            p.ProcessScs(Hex("C1 E1 C2 15"));

            Assert.Empty(errors);
            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "A B" }, Lines(job, 0));
        }

        /// <summary>
        /// SHY, X'CA', "prints as a normal hyphen (X'60')" (pp. 150-151); on code page 037 X'CA'
        /// itself is a different character.
        /// </summary>
        [Fact]
        public void ASyllableHyphenPrintsAsAHyphen()
        {
            var (p, errors) = Create();

            p.ProcessScs(Hex("C1 CA C2 15"));

            Assert.Empty(errors);
            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "A-B" }, Lines(job, 0));
        }

        [Fact]
        public void PresentationControlsAreAcceptedWithoutEffect()
        {
            var (p, errors) = Create();

            // ENP and INP "performs no function on the LU type 1 device, but it is accepted".
            p.ProcessScs(Hex("14 C1 24 15"));

            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "A" }, Lines(job, 0));
            Assert.Empty(errors);
        }

        [Fact]
        public void ALineStillBeingPrintedBelongsToTheJob()
        {
            var (p, _) = Create();

            p.ProcessScs(Hex("C1 C2"));

            PrintJob job = Assert.IsType<PrintJob>(p.TakeJob());
            Assert.Equal(new[] { "AB" }, Lines(job, 0));
        }
    }
}
