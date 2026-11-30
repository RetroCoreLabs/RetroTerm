//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Scripting;
using RetroTerm.Core.Session;
using RetroTerm.Ibm3270;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The faults the mainframe workspace audit of 28 November 2026 found in IND$FILE
    /// (docs\PLAN.md, "Faults found that need fixing whatever is decided"): the READY check on
    /// every surface, the .part file after a timeout, progress, asking before replacing, and the
    /// tab refusing input while a transfer owns it. The host's side is TK5's records of
    /// 23 November 2026 (HostFileTransferCommandTests).
    /// </summary>
    public class HostFileTransferFaultTests
    {
        // An ISPF-like full-screen panel: a protected title on row 0, "OPTION ===>" and an
        // unprotected input field on row 1 with the cursor in it. It is not READY, and
        // IND$FILE typed there is an ISPF command, not a TSO one (guide 08, common problems).
        private static readonly byte[] IspfPanel = Panel();

        // The file bytes of TK5's download record: two lines of 20 characters, each with CR LF.
        private const long DownloadBytes = 44;

        private static byte[] Panel()
        {
            var b = new List<byte> { Command3270.EraseWrite, 0x02, Order3270.SetBufferAddress, 0x40, 0x40, Order3270.StartField, 0x60 };
            b.AddRange(Ebcdic("ISPF PRIMARY OPTION MENU"));
            b.AddRange(new byte[] { Order3270.SetBufferAddress, 0xC1, 0x50, Order3270.StartField, 0x60 });
            b.AddRange(Ebcdic("OPTION ===>"));
            b.AddRange(new byte[] { Order3270.StartField, 0x40, Order3270.InsertCursor });
            return b.ToArray();
        }

        // EBCDIC code page 037 for capitals, digits, blank, '=' and '>'; enough for the screens here.
        internal static byte[] Ebcdic(string text)
        {
            byte[] bytes = new byte[text.Length];
            for (int i = 0; i < text.Length; i++)
            {
                char c = text[i];
                bytes[i] = c switch
                {
                    >= 'A' and <= 'I' => (byte)(0xC1 + (c - 'A')),
                    >= 'J' and <= 'R' => (byte)(0xD1 + (c - 'J')),
                    >= 'S' and <= 'Z' => (byte)(0xE2 + (c - 'S')),
                    >= '0' and <= '9' => (byte)(0xF0 + (c - '0')),
                    ' ' => 0x40,
                    '=' => 0x7E,
                    '>' => 0x6E,
                    ':' => 0x7A,
                    '.' => 0x4B,
                    '$' => 0x5B,
                    _ => throw new ArgumentException("no EBCDIC byte here for " + c),
                };
            }

            return bytes;
        }

        private static string TempPath(string what)
        {
            return Path.Combine(Path.GetTempPath(), "rtt-" + what + "-" + Guid.NewGuid().ToString("N") + ".txt");
        }

        private static CommandArgs Args(string path, string timeout = "10000")
        {
            return new CommandArgs().Set("path", path).Set("dataset", "RTTFT.TEXT").Set("mode", "ascii").Set("options", "").Set("timeout", timeout);
        }

        private static async Task PlayAsync(TerminalSession session, InMemoryConnection connection, byte[][] records, int from, int to)
        {
            for (int i = from; i < to; i++)
            {
                connection.SimulateReceive(records[i]);
                await session.FlushAsync();
            }
        }

        // ---- 1. The READY check is the same on every surface ---------------------------------

        [Fact]
        public async Task HostSendIsRefusedOnAnIspfPanelWithTheWindowsMessage()
        {
            var (session, connection, _) = await HostFileTransferCommandTests.Open(IspfPanel);
            string path = TempPath("ispf");
            File.WriteAllText(path, "X", Encoding.ASCII);
            try
            {
                CommandResult send = await new HostSendCommand().ExecuteAsync(session, Args(path).Set("overwrite", "yes"), TestContext.Current.CancellationToken);
                CommandResult receive = await new HostReceiveCommand().ExecuteAsync(session, Args(path + ".down"), TestContext.Current.CancellationToken);
                HostFilesOutcome window = await HostFileTransfer.UploadAsync(session, "RTTFT.TEXT", false, path, "", "", "", true, 1000, TestContext.Current.CancellationToken);

                // Script, MCP (the same command through the registry) and the window: one check,
                // one message, and nothing typed or sent.
                Assert.False(send.Success);
                Assert.Equal(HostFileTransfer.NotAtReadyMessage, send.Error);
                Assert.False(receive.Success);
                Assert.Equal(HostFileTransfer.NotAtReadyMessage, receive.Error);
                Assert.Equal(HostFileTransfer.NotAtReadyMessage, window.Message);
                Assert.Empty(connection.GetSentData());
                ScreenSnapshot screen = await session.ReadScreenAsync(stripTrailingBlanks: true);
                Assert.DoesNotContain("IND$FILE", screen.Text, StringComparison.Ordinal);
                Assert.False(File.Exists(path + ".down"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        // ---- 2. The .part file after a timeout -----------------------------------------------

        [Fact]
        public async Task ATimedOutDownloadDeletesItsPartFileWhenTheHostEndsIt()
        {
            var (session, connection, _) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            string path = TempPath("timeout");
            try
            {
                var clock = new HandClock();
                session.TransferTimeout = clock.WaitAsync;
                Task<CommandResult> run = new HostReceiveCommand().ExecuteAsync(session, Args(path, "300"), TestContext.Current.CancellationToken);
                await HostFilesTests.WaitForSentAsync(connection, 1);

                // The host opens the transfer and sends its data, then is slow: no Close yet.
                byte[][] records = HostFileTransferCommandTests.Tk5Download("TRANS03   File transfer complete");
                await PlayAsync(session, connection, records, 0, 4);
                clock.Fire();
                CommandResult result = await run;

                Assert.True(result.TimedOut, result.Error);
                Assert.Contains(DownloadBytes + " bytes had moved", result.Error, StringComparison.Ordinal);
                Assert.True(File.Exists(path + ".part"), "the host may still be writing the .part file");
                Assert.True(session.IsHostFileTransferRunning);

                // The host's late Close and message end the transfer: the .part file goes, and no
                // file appears under the real name, because the command already said it failed.
                await PlayAsync(session, connection, records, 4, records.Length);

                Assert.False(File.Exists(path + ".part"), "the .part file was left behind after the timed-out transfer ended");
                Assert.False(File.Exists(path));
                Assert.False(session.IsHostFileTransferRunning);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".part");
            }
        }

        [Fact]
        public async Task ATimedOutDownloadDeletesItsPartFileWhenTheConnectionEnds()
        {
            var (session, connection, _) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            string path = TempPath("timeout-drop");
            try
            {
                var clock = new HandClock();
                session.TransferTimeout = clock.WaitAsync;
                Task<CommandResult> run = new HostReceiveCommand().ExecuteAsync(session, Args(path, "300"), TestContext.Current.CancellationToken);
                await HostFilesTests.WaitForSentAsync(connection, 1);
                byte[][] records = HostFileTransferCommandTests.Tk5Download("TRANS03   File transfer complete");
                await PlayAsync(session, connection, records, 0, 4);
                clock.Fire();
                CommandResult result = await run;
                Assert.True(result.TimedOut, result.Error);
                Assert.True(File.Exists(path + ".part"));

                // The line drops: the host's message can never come now.
                connection.SimulateRemoteDrop();
                await WaitUntilAsync(() => !session.IsHostFileTransferRunning, "the transfer still owns the tab after the connection ended");

                Assert.False(File.Exists(path + ".part"), "the .part file was left behind after the connection ended");
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".part");
            }
        }

        // ---- 3. Progress ----------------------------------------------------------------------

        [Fact]
        public async Task ProgressReachesTheSessionAndStatusShowsIt()
        {
            var (session, connection, _) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            var seen = new List<long>();
            session.HostFileTransferProgress += seen.Add;
            string path = TempPath("progress");
            try
            {
                Task<CommandResult> run = new HostReceiveCommand().ExecuteAsync(session, Args(path), TestContext.Current.CancellationToken);
                await HostFilesTests.WaitForSentAsync(connection, 1);
                byte[][] records = HostFileTransferCommandTests.Tk5Download("TRANS03   File transfer complete");
                await PlayAsync(session, connection, records, 0, 4);

                // Mid-transfer: the bytes of the one data record, from RetroIO's Progress, and
                // STATUS (what a script or MCP can ask while HOSTRECEIVE waits) says so.
                Assert.Equal(new long[] { DownloadBytes }, seen.ToArray());
                Assert.Equal(DownloadBytes, session.HostFileTransferBytes);
                CommandResult status = await new StatusCommand().ExecuteAsync(session, CommandArgs.Empty, TestContext.Current.CancellationToken);
                Assert.Contains("host file transfer: running, " + DownloadBytes + " bytes moved", status.Output, StringComparison.Ordinal);

                await PlayAsync(session, connection, records, 4, records.Length);
                CommandResult result = await run;
                Assert.True(result.Success, result.Error);
                CommandResult after = await new StatusCommand().ExecuteAsync(session, CommandArgs.Empty, TestContext.Current.CancellationToken);
                Assert.DoesNotContain("host file transfer", after.Output, StringComparison.Ordinal);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".part");
            }
        }

        // ---- 4. Asking before replacing -------------------------------------------------------

        [Fact]
        public async Task HostReceiveRefusesToReplaceAPcFileWithoutOverwrite()
        {
            var (session, connection, _) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            string path = TempPath("replace");
            File.WriteAllText(path, "OLD", Encoding.ASCII);
            try
            {
                CommandResult result = await new HostReceiveCommand().ExecuteAsync(session, Args(path), TestContext.Current.CancellationToken);

                Assert.False(result.Success);
                Assert.Equal("The PC file " + path + " is already there. Nothing was sent. Say what to do with it: exists=replace, exists=append or exists=refuse.", result.Error);
                Assert.Equal("OLD", File.ReadAllText(path, Encoding.ASCII));
                Assert.Empty(connection.GetSentData());

                // The window's own Download path refuses the same way when nobody agreed.
                HostFilesOutcome window = await HostFileTransfer.DownloadAsync(session, "RTTFT.TEXT", false, path, ExistingPcFile.Refuse, 1000, TestContext.Current.CancellationToken);
                Assert.Equal(result.Error, window.Message);
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public async Task HostSendRefusesEveryUploadWithoutOverwriteButAppend()
        {
            var (session, connection, _) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            string path = TempPath("upload");
            File.WriteAllText(path, "X", Encoding.ASCII);
            try
            {
                CommandResult result = await new HostSendCommand().ExecuteAsync(session, Args(path), TestContext.Current.CancellationToken);

                Assert.False(result.Success);
                Assert.Equal("Sending to RTTFT.TEXT replaces it if it is already on the host. RetroTerm cannot check that first. Nothing was sent. Give overwrite=yes to go ahead.", result.Error);
                Assert.Empty(connection.GetSentData());

                // APPEND adds to the data set instead of replacing it, so it needs no consent.
                Assert.Null(HostFileTransfer.WhatWouldBeReplaced(true, "RTTFT.TEXT", path, "append"));
            }
            finally
            {
                File.Delete(path);
            }
        }

        // HOSTRECEIVE of TK5's two-line download onto a PC file holding "OLD\r\n", with extra
        // arguments; returns the result, the file afterwards and the Enter that typed the command.
        private static async Task<(CommandResult Result, string File, string Typed)> ReceiveOntoAsync(Func<CommandArgs, CommandArgs> more)
        {
            var (session, connection, _) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            string path = TempPath("exists");
            File.WriteAllText(path, "OLD" + Environment.NewLine, Encoding.ASCII);
            try
            {
                Task<CommandResult> run = new HostReceiveCommand().ExecuteAsync(session, more(Args(path)), TestContext.Current.CancellationToken);
                string typed = string.Empty;
                Task first = await Task.WhenAny(run, HostFilesTests.WaitForSentAsync(connection, 1));
                if (first != run)
                {
                    byte[] enter = connection.GetSentData()[0];
                    typed = BitConverter.ToString(enter, 6);
                    byte[][] records = HostFileTransferCommandTests.Tk5Download("TRANS03   File transfer complete");
                    for (int i = 0; i < records.Length; i++)
                    {
                        connection.SimulateReceive(records[i]);
                        await session.FlushAsync();
                    }
                }

                CommandResult result = await run;
                return (result, File.ReadAllText(path, Encoding.ASCII), typed);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".part");
            }
        }

        private const string Received = "HELLO FROM RETROTERM\r\nLINE TWO OF THE TEST\r\n";

        private static string Pc(string text) => text.Replace("\r\n", Environment.NewLine, StringComparison.Ordinal);

        [Fact]
        public async Task ExistsAppendAddsTheDownloadToTheEndOfThePcFile()
        {
            var (result, file, typed) = await ReceiveOntoAsync(a => a.Set("exists", "append"));

            Assert.True(result.Success, result.Error);
            Assert.Equal(Pc("OLD\r\n" + Received), file);
            Assert.Equal(BitConverter.ToString(Ebcdic("IND$FILE GET RTTFT.TEXT ASCII CRLF")), typed);
        }

        [Fact]
        public async Task AppendInTheOptionsAppendsOnThePcAndIsNotSentToTheHost()
        {
            // Bug B3: until 30 November 2026 APPEND went to the host and the PC file was replaced.
            var (result, file, typed) = await ReceiveOntoAsync(a => a.Set("options", "APPEND"));

            Assert.True(result.Success, result.Error);
            Assert.Equal(Pc("OLD\r\n" + Received), file);
            Assert.Equal(BitConverter.ToString(Ebcdic("IND$FILE GET RTTFT.TEXT ASCII CRLF")), typed);
        }

        [Fact]
        public async Task ExistsReplaceReplacesThePcFile()
        {
            var (result, file, _) = await ReceiveOntoAsync(a => a.Set("exists", "replace"));

            Assert.True(result.Success, result.Error);
            Assert.Equal(Pc(Received), file);
        }

        [Fact]
        public async Task ExistsRefuseAndDisagreeingChoicesSendNothing()
        {
            var (refused, file, typed) = await ReceiveOntoAsync(a => a.Set("exists", "refuse"));
            Assert.False(refused.Success);
            Assert.EndsWith("is already there and exists=refuse was given. Nothing was sent.", refused.Error, StringComparison.Ordinal);
            Assert.Equal(Pc("OLD\r\n"), file);
            Assert.Equal(string.Empty, typed);

            var (both, _, typedBoth) = await ReceiveOntoAsync(a => a.Set("exists", "append").Set("overwrite", "yes"));
            Assert.False(both.Success);
            Assert.Equal("overwrite=yes means replace, but exists=append was given too. Give only one.", both.Error);
            Assert.Equal(string.Empty, typedBoth);
        }

        [Fact]
        public void TheExistsChoicesAreDeclaredOnHostReceive()
        {
            // Declared on the metadata, so the script parser refuses another word at parse time and
            // MCP lists the same three.
            IReadOnlyList<CommandParameter> parameters = new HostReceiveCommand().Parameters;
            CommandParameter? exists = null;
            for (int i = 0; i < parameters.Count; i++)
            {
                if (parameters[i].Name == "exists")
                {
                    exists = parameters[i];
                }
            }

            Assert.NotNull(exists);
            Assert.Equal(new[] { "replace", "append", "refuse" }, exists!.AllowedValues);
            Assert.False(exists.Required);
        }

        [Fact]
        public void TheOverwriteParameterIsDeclaredOnBothCommands()
        {
            // Declared on the metadata, so the script parser and the MCP tool list both offer it.
            ISessionCommand[] commands = { new HostSendCommand(), new HostReceiveCommand() };
            for (int c = 0; c < commands.Length; c++)
            {
                bool found = false;
                for (int i = 0; i < commands[c].Parameters.Count; i++)
                {
                    CommandParameter p = commands[c].Parameters[i];
                    if (p.Name == "overwrite")
                    {
                        found = true;
                        Assert.Equal(CommandParameterType.Bool, p.Type);
                        Assert.False(p.Required);
                        Assert.Equal("false", p.DefaultValue);
                    }
                }

                Assert.True(found, commands[c].Name + " has no overwrite parameter");
            }
        }

        // ---- 5. The tab is the transfer's while it runs ---------------------------------------

        [Fact]
        public async Task WhileATransferRunsTheTabRefusesScriptsAndKeys()
        {
            var (session, connection, emulator) = await HostFileTransferCommandTests.Open(HostFilesTests.Ready);
            var registry = new CommandRegistry();
            BuiltinCommands.RegisterAll(registry);
            var states = new List<bool>();
            session.TransferStateChanged += states.Add;
            string path = TempPath("owns");
            try
            {
                Task<CommandResult> run = registry.ExecuteAsync("HOSTRECEIVE", session, Args(path), TestContext.Current.CancellationToken);
                await HostFilesTests.WaitForSentAsync(connection, 1);
                Assert.True(session.IsHostFileTransferRunning);
                Assert.True(session.IsTransferActive, "the XFR indicator reads IsTransferActive");

                // A script: SEND and SENDKEY are refused by name, before anything is typed.
                var parser = new ScriptParser(registry);
                ParsedScript script = parser.Parse("SEND \"ZZZ\"\n");
                Assert.True(script.IsValid);
                ScriptRunResult scripted = await new ScriptRunner(registry).RunAsync(script, session, TestContext.Current.CancellationToken);
                Assert.False(scripted.Success);
                Assert.Contains(TerminalSession.HostFileTransferRunningMessage, scripted.Error, StringComparison.Ordinal);
                CommandResult key = await registry.ExecuteAsync("SENDKEY", session, new CommandArgs().Set("key", "IBM.ENTER"), TestContext.Current.CancellationToken);
                Assert.False(key.Success);
                Assert.Equal(TerminalSession.HostFileTransferRunningMessage, key.Error);

                // The keyboard: typed text and Enter are taken and do nothing.
                Assert.True(emulator.HandleText("QQQ"));
                Assert.True(emulator.HandleKey("Enter", false, false, false));
                await session.FlushAsync();
                ScreenSnapshot screen = await session.ReadScreenAsync(stripTrailingBlanks: true);
                Assert.DoesNotContain("QQQ", screen.Text, StringComparison.Ordinal);
                Assert.DoesNotContain("ZZZ", screen.Text, StringComparison.Ordinal);
                Assert.Single(connection.GetSentData());

                // The host ends the transfer: the tab is free again.
                byte[][] records = HostFileTransferCommandTests.Tk5Download("TRANS03   File transfer complete");
                await PlayAsync(session, connection, records, 0, records.Length);
                CommandResult result = await run;
                Assert.True(result.Success, result.Error);
                Assert.False(session.IsHostFileTransferRunning);
                Assert.Equal(new[] { true, false }, states.ToArray());
                CommandResult typed = await registry.ExecuteAsync("SEND", session, new CommandArgs().Set("text", "ZZZ"), TestContext.Current.CancellationToken);
                Assert.True(typed.Success, typed.Error);
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".part");
            }
        }

        // ---- 8. A hidden field never reaches a log -------------------------------------------

        [Collection("ProtocolTracer")]
        public sealed class HiddenInput
        {
            // A TSO-like logon screen: "PASSWORD ===>" protected, then a non-display unprotected
            // field (attribute X'4C': unprotected, display bits B'11', GA23-0059-4 p. 4-13) eight
            // long with the cursor in it, then a protected attribute to end it.
            private static byte[] LogonScreen()
            {
                var b = new List<byte> { Command3270.EraseWrite, 0x02, Order3270.SetBufferAddress, 0x40, 0x40, Order3270.StartField, 0x60 };
                b.AddRange(Ebcdic("PASSWORD ===>"));
                b.AddRange(new byte[] { Order3270.StartField, 0x4C, Order3270.InsertCursor, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, 0x00, Order3270.StartField, 0x60 });
                return b.ToArray();
            }

            private sealed class CapturingLogger : ISessionDataLogger
            {
                public List<byte[]> Outgoing { get; } = new List<byte[]>();

                public bool IsLogging => true;

                public void Start(string filePath, SessionLogFormat format)
                {
                }

                public void Stop()
                {
                }

                public void LogIncoming(ReadOnlySpan<byte> data)
                {
                }

                public void LogOutgoing(ReadOnlySpan<byte> data) => Outgoing.Add(data.ToArray());

                public void Dispose()
                {
                }
            }

            [Fact]
            public async Task APasswordTypedIntoAHiddenFieldIsInNoLogOrTrace()
            {
                RetroTerm.Core.Logging.ProtocolTracer.ResetForTesting();
                RetroTerm.Core.Logging.LogLevel oldLevel = RetroTerm.Core.Logging.ApplicationLogger.MinimumLevel;
                var logged = new List<byte[]>();
                Action<RetroTerm.Core.Logging.LogEntry> onLog = e =>
                {
                    if (e.RawBytes != null)
                    {
                        lock (logged)
                        {
                            logged.Add(e.RawBytes);
                        }
                    }
                };
                RetroTerm.Core.Logging.ApplicationLogger.MinimumLevel = RetroTerm.Core.Logging.LogLevel.Debug;
                RetroTerm.Core.Logging.ApplicationLogger.LogAdded += onLog;
                RetroTerm.Core.Logging.ProtocolTracer.Enabled = true;
                try
                {
                    var (session, connection, emulator) = await HostFileTransferCommandTests.Open(LogonScreen());
                    var logger = new CapturingLogger();
                    session.DataLogger = logger;

                    // Typed as a person types (the keyboard path), then Enter.
                    Assert.True(emulator.HandleText("SECRET1"));
                    Assert.True(emulator.HandleKey("Enter", false, false, false));
                    await session.FlushAsync();

                    byte[] secret = Ebcdic("SECRET1");

                    // It went to the host, which needs it ...
                    Assert.Single(connection.GetSentData());
                    Assert.True(Holds(connection.GetSentData()[0], secret), "the password did not reach the host at all");

                    // ... and into no log: the session data log (LOGSTART), the protocol trace
                    // (Protocol Monitor, TRACEREAD, terminal_traceread) and the application
                    // log's byte dump.
                    Assert.Single(logger.Outgoing);
                    Assert.False(Holds(logger.Outgoing[0], secret), "the session data log holds the password");
                    Assert.Equal(connection.GetSentData()[0].Length, logger.Outgoing[0].Length);
                    RetroTerm.Core.Logging.ProtocolTraceEntry[] trace = RetroTerm.Core.Logging.ProtocolTracer.GetEntries();
                    Assert.NotEmpty(trace);
                    bool decodedTheEnter = false;
                    for (int i = 0; i < trace.Length; i++)
                    {
                        Assert.False(Holds(trace[i].Bytes, secret), "the protocol trace holds the password: " + trace[i].Rendered);
                        Assert.DoesNotContain("SECRET1", trace[i].Rendered, StringComparison.Ordinal);

                        // The 3270 decoder shows the text of every field as a detail line
                        // (29 November 2026); it reads the same redacted copy, so the hidden
                        // field shows as asterisks.
                        Assert.DoesNotContain("SECRET1", trace[i].Arguments, StringComparison.Ordinal);
                        for (int d = 0; d < trace[i].Details.Length; d++)
                        {
                            Assert.DoesNotContain("SECRET1", trace[i].Details[d], StringComparison.Ordinal);
                            if (trace[i].Direction == RetroTerm.Core.Logging.TraceDirection.Tx
                                && trace[i].Kind == RetroTerm.Core.Logging.TraceKind.Record
                                && trace[i].Name == "Enter"
                                && trace[i].Details[d] == "text \"*******\" (7 chars)")
                            {
                                decodedTheEnter = true;
                            }
                        }
                    }

                    Assert.True(decodedTheEnter, "the Enter record was not decoded by the 3270 decoder with the field as asterisks");

                    lock (logged)
                    {
                        Assert.NotEmpty(logged);
                        for (int i = 0; i < logged.Count; i++)
                        {
                            Assert.False(Holds(logged[i], secret), "the application log holds the password");
                        }
                    }

                    // The screen (what a screenshot, a recording and READSCREEN take) never showed it.
                    ScreenSnapshot screen = await session.ReadScreenAsync(stripTrailingBlanks: true);
                    Assert.DoesNotContain("SECRET1", screen.Text, StringComparison.Ordinal);
                }
                finally
                {
                    RetroTerm.Core.Logging.ApplicationLogger.LogAdded -= onLog;
                    RetroTerm.Core.Logging.ApplicationLogger.MinimumLevel = oldLevel;
                    RetroTerm.Core.Logging.ProtocolTracer.ResetForTesting();
                }
            }

            [Fact]
            public void ADisplayedFieldIsLoggedAsItIs()
            {
                // The redaction is for hidden fields only: a record from a normal field is the
                // same array, untouched.
                var emulator = new Ibm3270Emulator();
                emulator.ProcessData(HostFileTransferCommandTests.Screen);
                byte[] record = { 0x7D, 0x40, 0xC6, Order3270.SetBufferAddress, 0x40, 0xC6, 0xC8, 0xC9 };
                Assert.Same(record, emulator.RedactHiddenInput(record));
            }

            private static bool Holds(byte[] haystack, byte[] needle)
            {
                return haystack.AsSpan().IndexOf(needle) >= 0;
            }
        }

        /// <summary>
        /// A transfer timeout that runs out only when the test says so, so the test never races
        /// the wall clock on a busy machine. Fire may come before the transfer asks for its
        /// timeout; the timeout then runs out at once.
        /// </summary>
        private sealed class HandClock
        {
            private readonly TaskCompletionSource _due = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);

            public void Fire() => _due.TrySetResult();

            public Task WaitAsync(int milliseconds, CancellationToken cancellationToken) => _due.Task.WaitAsync(cancellationToken);
        }

        private static async Task WaitUntilAsync(Func<bool> condition, string what)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            while (!condition())
            {
                Assert.True(clock.ElapsedMilliseconds < 10000, what);
                await Task.Delay(10, TestContext.Current.CancellationToken);
            }
        }
    }
}
