//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Protocols.Net;
using RetroTerm.Core.Session;
using RetroTerm.Ibm3270;

using Xunit;
using RetroTerm.Core.Terminal.Printing;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The Hercules line printer on a socket: the paper rules, the tab, and a whole session against
    /// a fake Hercules in this process.
    /// </summary>
    /// <remarks>
    /// The bytes the fake sends are built the way Hercules builds them (SDL Hyperion printer.c,
    /// commit e4b3c8b8): a line's text, then X'0A' per line spaced (SpaceLines), X'0D' for space 0
    /// (write without spacing), X'0C' for a skip to channel 1 at or above the current line
    /// (SkipToChannel). No live Hercules is needed or used.
    /// </remarks>
    public class LinePrinterTests
    {
        private static readonly TimeSpan Deadline = TimeSpan.FromSeconds(10);

        // What Hercules sends for one CCW, as described in the class remarks.
        private static string WriteAndSpace(string text, int lines) => text + new string('\n', lines);

        private static string WriteWithoutSpacing(string text) => text + "\r";

        private const string SkipToChannel1 = "\f";

        private static byte[] Bytes(string text) => Encoding.Latin1.GetBytes(text);

        private static PrintJob Print(params string[] parts)
        {
            var paper = new LinePrinterPaper();
            for (int i = 0; i < parts.Length; i++)
            {
                paper.Write(Bytes(parts[i]));
            }

            PrintJob? job = paper.TakeJob();
            Assert.NotNull(job);
            return job;
        }

        [Fact]
        public void EachSpacedLineIsALineAndDoubleSpacingLeavesABlankLine()
        {
            PrintJob job = Print(SkipToChannel1, WriteAndSpace("LINE ONE", 1), WriteAndSpace("LINE TWO", 2), WriteAndSpace("LINE THREE", 1));

            Assert.Equal(1, job.PageCount);
            Assert.Equal(new[] { "LINE ONE", "LINE TWO", string.Empty, "LINE THREE" }, job.Page(0));
        }

        [Fact]
        public void AFormFeedStartsANewSheetButTheJobsFirstOneDoesNotMakeAnEmptyPage()
        {
            PrintJob job = Print(SkipToChannel1, WriteAndSpace("PAGE 1", 1), SkipToChannel1, WriteAndSpace("PAGE 2", 1), SkipToChannel1);

            // The leading X'0C' is the skip to the top that the job starts with; the trailing one
            // ejects the last sheet and starts no page of this job.
            Assert.Equal(2, job.PageCount);
            Assert.Equal(new[] { "PAGE 1" }, job.Page(0));
            Assert.Equal(new[] { "PAGE 2" }, job.Page(1));
            Assert.Equal("PAGE 1\n\fPAGE 2\n", job.ToText("\n"));
        }

        [Fact]
        public void TwoSkipsInARowFeedABlankSheet()
        {
            PrintJob job = Print(WriteAndSpace("A", 1), SkipToChannel1, SkipToChannel1, WriteAndSpace("B", 1));

            Assert.Equal(3, job.PageCount);
            Assert.Empty(job.Page(1));
        }

        [Fact]
        public void AnOverprintedLineKeepsItsInkAndFillsOnlyTheBlankColumns()
        {
            var paper = new LinePrinterPaper();
            paper.Write(Bytes(WriteWithoutSpacing("TOTAL    12") + WriteAndSpace("_____", 1)));
            paper.Write(Bytes(WriteWithoutSpacing("BOLD") + WriteAndSpace("BOLD", 1)));
            Assert.Equal(2, paper.OverprintedLines);
            PrintJob? job = paper.TakeJob();
            Assert.NotNull(job);

            Assert.Equal(new[] { "TOTAL    12", "BOLD" }, job.Page(0));
            Assert.Equal(0, paper.OverprintedLines);
        }

        [Fact]
        public void AnOverprintPassLongerThanTheLineExtendsIt()
        {
            PrintJob job = Print(WriteWithoutSpacing("AB") + WriteAndSpace("  CD", 1));

            Assert.Equal(new[] { "ABCD" }, job.Page(0));
        }

        [Fact]
        public void BytesAboveX7FAreCodePage437AndOtherControlBytesPrintBlank()
        {
            var paper = new LinePrinterPaper();

            // X'83' is a-circumflex and X'9C' the pound sign in code page 437; X'05' is a control
            // byte from inside the guest's line.
            paper.Write(new byte[] { 0x83, 0x9C, 0x05, (byte)'X', 0x0A });
            PrintJob? job = paper.TakeJob();
            Assert.NotNull(job);

            Assert.Equal("â£ X", job.Page(0)[0]);
            Assert.Equal(1, paper.OtherControlBytes);
        }

        [Fact]
        public void BytesSplitAnywhereMakeTheSameJob()
        {
            string stream = SkipToChannel1 + WriteAndSpace("HELLO", 1) + WriteWithoutSpacing("WORLD") + WriteAndSpace("_____", 1) + SkipToChannel1 + WriteAndSpace("END", 1);
            string whole = Print(stream).ToText("\n");
            var parts = new List<string>();
            for (int i = 0; i < stream.Length; i++)
            {
                parts.Add(stream.Substring(i, 1));
            }

            Assert.Equal(whole, Print(parts.ToArray()).ToText("\n"));
        }

        [Fact]
        public void ALineStillOnTheHeadAtTheEndOfAJobIsPrinted()
        {
            PrintJob job = Print("NO NEWLINE");

            Assert.Equal(new[] { "NO NEWLINE" }, job.Page(0));
        }

        [Fact]
        public void ARecordedTk5JobIsSevenSheetsWithItsDataOnTheSixth()
        {
            // Recorded from the TK5 test container on 29 November 2026: printer 00E (JES2
            // PRINTER1, class A) made a sockdev printer, one IEBGENER job submitted with MSGCLASS=A.
            byte[] recorded = System.IO.File.ReadAllBytes(System.IO.Path.Combine(AppContext.BaseDirectory, "Ibm3270", "Recordings", "tk5-1403-jes2-job.bin"));
            Assert.Equal(9950, recorded.Length);
            var paper = new LinePrinterPaper();
            paper.Write(recorded);

            // X'0D' then X'0C' after IEBGENER's last line is a write without spacing and a skip,
            // not an overprint: nothing is printed over that line.
            Assert.Equal(0, paper.OverprintedLines);
            PrintJob? job = paper.TakeJob();
            Assert.NotNull(job);

            // Start separator, JES2 job log, JCL, step messages, IEBGENER's report, the data, end
            // separator. The stream has no leading X'0C' and one trailing X'0C' that starts no page.
            Assert.Equal(7, job.PageCount);
            Assert.StartsWith("****A  START  JOB   43  LPRTEST", job.Page(0)[job.Page(0).Count - 1], StringComparison.Ordinal);
            Assert.Equal("                                                J E S 2   J O B   L O G", job.Page(1)[0]);
            Assert.Equal("PROCESSING ENDED AT EOD", job.Page(4)[job.Page(4).Count - 1]);
            Assert.Equal(new[] { "FIRST LINE OF THE TEST PRINTOUT", "SECOND LINE, ABC 123" }, job.Page(5));
            Assert.StartsWith("****A   END   JOB   43  LPRTEST", job.Page(6)[job.Page(6).Count - 1], StringComparison.Ordinal);
            Assert.Equal(0, paper.OtherControlBytes);
        }

        [Fact]
        public void NothingReceivedIsNoJob()
        {
            Assert.Null(new LinePrinterPaper().TakeJob());
        }

        [Fact]
        public void TheQuietTimeEndsAJobAndTheNextDataStartsANewOne()
        {
            DateTime now = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
            var printer = new LinePrinterEmulator(() => now);
            var output = new CapturingOutput();
            printer.Configure(output, 5);
            printer.ConnectionStatusChanged(ConnectionStatus.Connected);

            printer.ProcessData(Bytes(WriteAndSpace("JOB 1", 1)));
            now = now.AddSeconds(4);
            Assert.False(printer.CheckQuietTime(now));
            now = now.AddSeconds(1);
            Assert.True(printer.CheckQuietTime(now));
            Assert.False(printer.CheckQuietTime(now.AddSeconds(30)));

            printer.ProcessData(Bytes(WriteAndSpace("JOB 2", 1)));
            printer.ConnectionStatusChanged(ConnectionStatus.Disconnected);

            Assert.Equal(new[] { "JOB 1\n", "JOB 2\n" + PrintJob.IncompleteLine + "\n" }, output.Texts.ToArray());
            Assert.Equal("5 seconds with no data", printer.Jobs[0].EndedBy);
            Assert.Equal("the connection closed, job incomplete", printer.Jobs[1].EndedBy);
        }

        [Fact]
        public void AQuietTimeOfZeroNeverEndsAJob()
        {
            DateTime now = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
            var printer = new LinePrinterEmulator(() => now);
            printer.Configure(new CapturingOutput(), 0);
            printer.ProcessData(Bytes(WriteAndSpace("X", 1)));

            Assert.False(printer.CheckQuietTime(now.AddHours(1)));
            Assert.Empty(printer.Jobs);
        }

        [Fact]
        public void AJobThatCannotBeWrittenWaitsAndIsWrittenWhenTheOutputWorksAgain()
        {
            DateTime now = new DateTime(2026, 11, 29, 12, 0, 0, DateTimeKind.Utc);
            var printer = new LinePrinterEmulator(() => now);
            var output = new CapturingOutput { Fails = true };
            printer.Configure(output, 0);

            printer.ProcessData(Bytes(WriteAndSpace("KEEP ME", 1)));
            printer.ConnectionStatusChanged(ConnectionStatus.Disconnected);
            Assert.False(printer.IsReady);
            Assert.True(printer.Jobs[0].Failed);
            Assert.Contains("folder is read-only", printer.LastProblem, StringComparison.Ordinal);

            output.Fails = false;
            Assert.False(printer.RetryWhenNotReady(now.AddSeconds(PrintJobQueue.NotReadyRetrySeconds - 1)));
            Assert.True(printer.RetryWhenNotReady(now.AddSeconds(PrintJobQueue.NotReadyRetrySeconds)));
            Assert.True(printer.IsReady);
            Assert.Null(printer.LastProblem);
            // The connection closed with the job open, so it is marked incomplete.
            Assert.Equal(new[] { "KEEP ME\n" + PrintJob.IncompleteLine + "\n" }, output.Texts.ToArray());
        }

        [Fact]
        public async Task ASessionAgainstAFakeHerculesSocketWritesOneFilePerJob()
        {
            CancellationToken token = TestContext.Current.CancellationToken;
            using var listener = new TcpListener(IPAddress.Loopback, 0);
            listener.Start();
            int port = ((IPEndPoint)listener.LocalEndpoint).Port;

            var printer = new LinePrinterEmulator();
            var output = new CapturingOutput();
            printer.Configure(output, 0);
            var session = new TerminalSession(printer, "Test");
            IConnection connection = ConnectionFactory.CreateConnection(new ConnectionFactory.ConnectionParameters
            {
                Protocol = ConnectionFactory.ProtocolType.LinePrinter,
                Host = "127.0.0.1",
                Port = port,
            });
            Assert.IsType<LinePrinterConnection>(connection);

            Task<Socket> accept = listener.AcceptSocketAsync(token).AsTask();
            await session.ConnectAsync(connection, token);
            using (Socket hercules = await accept.WaitAsync(Deadline, token))
            {
                await hercules.SendAsync(Bytes(SkipToChannel1 + WriteAndSpace("J E S 2  JOB LOG", 2) + WriteAndSpace("IEF142I STEP1 - STEP WAS EXECUTED", 1)), token);
                await hercules.SendAsync(Bytes(SkipToChannel1 + WriteAndSpace("PAGE TWO", 1) + SkipToChannel1), token);

                // Hercules is told nothing: a key pressed in the tab sends no byte.
                await session.SendBytesAsync(Bytes("Q"), token);
                hercules.Shutdown(SocketShutdown.Send);

                // The client must not have written anything before it saw the close.
                var buffer = new byte[16];
                int read = await hercules.ReceiveAsync(buffer, token).AsTask().WaitAsync(Deadline, token);
                Assert.Equal(0, read);
            }

            string text = await output.Written.Task.WaitAsync(Deadline, token);
            await session.FlushAsync();

            Assert.Equal("J E S 2  JOB LOG\n\nIEF142I STEP1 - STEP WAS EXECUTED\n\fPAGE TWO\n" + PrintJob.IncompleteLine + "\n", text);
            PrintedJob job = Assert.Single(printer.Jobs);
            Assert.Equal(2, job.Pages);
            Assert.Equal("the connection closed, job incomplete", job.EndedBy);
            Assert.Equal(1, ((LinePrinterConnection)connection).BytesNotSent);

            await session.DisconnectAsync();
        }

        [Fact]
        public void TheLinePrinterProtocolIsNamedOnceAndItsTerminalIsTheLinePrinter()
        {
            Assert.Equal(ConnectionFactory.ProtocolType.LinePrinter, ConnectionFactory.ParseProtocolType("lineprinter"));
            Assert.Equal("LinePrinter", ConnectionFactory.ProtocolName(ConnectionFactory.ProtocolType.LinePrinter));
            Assert.Contains("lineprinter", ConnectionFactory.ProtocolNames);
            Assert.Contains("lineprinter", ConnectionFactory.OpenableProtocolNames);
            Assert.Equal(ConnectionFactory.LinePrinterTerminal, ConnectionFactory.EmulatorTypeFor(ConnectionFactory.ProtocolType.LinePrinter, "VT100"));
            Assert.IsType<LinePrinterEmulator>(EmulatorFactory.CreateForConnection(new ConnectionFactory.ConnectionParameters
            {
                Protocol = ConnectionFactory.ProtocolType.LinePrinter,
                EmulatorType = ConnectionFactory.LinePrinterTerminal,
                Width = 80,
                Height = 24,
            }));
            Assert.Equal(1403, ConnectionFactory.DefaultPortFor(ConnectionFactory.ProtocolType.LinePrinter));
        }

        [Fact]
        public void TheTerminalBoxOffersOnlyTheLinePrinterAndGivesBackTheEarlierChoice()
        {
            var tracker = new TerminalChoiceTracker();
            tracker.Update(ConnectionFactory.ProtocolType.Telnet, "VT220", out _, out _);

            tracker.Update(ConnectionFactory.ProtocolType.LinePrinter, "VT220", out string[]? choices, out string? select);
            Assert.Equal(new[] { ConnectionFactory.LinePrinterTerminal }, choices);
            Assert.Equal(ConnectionFactory.LinePrinterTerminal, select);

            // From one fixed list to the other and back to a stream protocol: the VT220 returns.
            tracker.Update(ConnectionFactory.ProtocolType.TN3270, select, out choices, out select);
            Assert.Equal(ConnectionFactory.Ibm3270Displays, choices);
            tracker.Update(ConnectionFactory.ProtocolType.Telnet, select, out choices, out select);
            Assert.Equal("VT220", select);
        }

        [Fact]
        public void ThePrinterSettingsApplyToALinePrinterButThePartnerDisplayDoesNot()
        {
            var args = new CommandArgs();
            args.Set(Ibm3270ConnectionSettings.PrinterOutputArgument, "PDF");
            args.Set(Ibm3270ConnectionSettings.PrinterQuietSecondsArgument, "9");
            Assert.Null(Ibm3270ConnectionSettings.ReadChoices(args, ConnectionFactory.ProtocolType.LinePrinter, ConnectionFactory.LinePrinterTerminal, out Ibm3270Choices choices));
            Assert.Equal(ConnectionFactory.PrinterOutputs.Pdf, choices.PrinterOutput);
            Assert.Equal(9, choices.PrinterQuietSeconds);

            var associate = new CommandArgs();
            associate.Set(Ibm3270ConnectionSettings.PrinterAssociateArgument, "TERM0001");
            string? problem = Ibm3270ConnectionSettings.ReadChoices(associate, ConnectionFactory.ProtocolType.LinePrinter, ConnectionFactory.LinePrinterTerminal, out _);
            Assert.NotNull(problem);
            Assert.Contains("not a line printer", problem, StringComparison.Ordinal);

            var reader = new CommandArgs();
            reader.Set(Ibm3270ConnectionSettings.ReaderPortArgument, "3505");
            Assert.NotNull(Ibm3270ConnectionSettings.ReadChoices(reader, ConnectionFactory.ProtocolType.LinePrinter, ConnectionFactory.LinePrinterTerminal, out _));
        }

        [Fact]
        public void ConnshowListsTheLinePrinterSettingsWithoutThePartnerDisplay()
        {
            var sb = new StringBuilder();
            Ibm3270ConnectionSettings.Describe(new HostConfiguration
            {
                Protocol = "LinePrinter",
                Host = "localhost",
                Port = 1403,
                EmulatorType = ConnectionFactory.LinePrinterTerminal,
                PrinterQuietSeconds = 3,
            }, sb);
            string text = sb.ToString();

            Assert.Contains("seconds with no data that end a job: 3", text, StringComparison.Ordinal);
            Assert.DoesNotContain("partner", text, StringComparison.Ordinal);
            Assert.DoesNotContain("card reader", text, StringComparison.Ordinal);
        }

        // Collects each job's text; can be told to fail like a read-only folder.
        private sealed class CapturingOutput : IPrintJobOutput
        {
            public volatile bool Fails;

            public List<string> Texts { get; } = new List<string>();

            public TaskCompletionSource<string> Written { get; } = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);

            public string Description => "a test";

            public string Write(PrintJob job, int number, DateTime localTime)
            {
                if (Fails)
                {
                    throw new UnauthorizedAccessException("folder is read-only");
                }

                string text = job.ToText("\n");
                Texts.Add(text);
                Written.TrySetResult(text);
                return "job " + number;
            }
        }
    }
}
