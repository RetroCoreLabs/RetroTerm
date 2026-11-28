//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Protocols;
using RetroTerm.Core.Session;
using RetroTerm.Core.Terminal.Input;
using RetroTerm.Ibm3270;

namespace RetroTerm.Tests.Oracle
{
    /// <summary>
    /// A 3270 client the replay drives: RetroTerm, or s3270 as the reference.
    /// </summary>
    internal interface IOracleClient : IAsyncDisposable
    {
        string Name { get; }

        /// <summary>
        /// Starts connecting to the replay host. The task may finish only once the replay has
        /// sent the negotiation, so it is awaited after the first record, not at once.
        /// </summary>
        Task ConnectAsync(int port);

        /// <summary>
        /// Waits until everything the host has sent so far is on the screen. Called after the
        /// replay host's timing mark came back, with the number of records it has sent.
        /// </summary>
        Task SettleAsync(int recordsSent);

        Task TypeAsync(string text);

        Task PressAsync(string key);

        Task<OracleScreen> ReadAsync();

        /// <summary>
        /// Waits until the last key that sent an AID has finished on the client's side. Called
        /// only after a host write that restores the keyboard.
        /// </summary>
        Task AidFinishedAsync();

        /// <summary>
        /// Starts an IND$FILE transfer the way the client's own user would: the client types the
        /// IND$FILE command and answers the host's transfer records. Returns once it has started;
        /// the transfer itself goes on while the replay sends the host's records.
        /// </summary>
        Task StartTransferAsync(TransferLine transfer);

        /// <summary>
        /// Waits for the transfer started last to end, and fails, naming the client, when it did
        /// not end well.
        /// </summary>
        /// <returns>
        /// What the transfer gave, in the same form for every client: "sent" for an upload, and
        /// "received " and the PC file's bytes as hex for a download.
        /// </returns>
        Task<string> FinishTransferAsync();
    }

    /// <summary>
    /// RetroTerm's own 3270: the same session, Tn3270Connection and emulator the app uses.
    /// </summary>
    internal sealed class RetroTermOracleClient : IOracleClient
    {
        private readonly Ibm3270Emulator _emulator;
        private readonly TerminalSession _session;
        private readonly int _model;
        private int _recordsReceived;

        // The transfer running (HOSTSEND or HOSTRECEIVE, the commands a script and MCP run), and
        // its PC file.
        private Task<RetroTerm.Core.Commands.CommandResult>? _transfer;
        private TransferLine? _transferLine;
        private string _transferPath = string.Empty;

        public RetroTermOracleClient(HostRecording recording)
        {
            _model = recording.Model;
            _emulator = recording.OversizeColumns > 0
                ? new Ibm3270Emulator(recording.Model, recording.OversizeColumns, recording.OversizeRows)
                : new Ibm3270Emulator(recording.Model);
            _session = new TerminalSession(_emulator, "replay");
        }

        public string Name => "RetroTerm";

        public Task ConnectAsync(int port)
        {
            // A model's own screen goes through the same ConnectionFactory the app uses. A larger
            // screen has no connection setting yet (docs\PLAN.md), so its connection is made
            // directly with the name the emulator announces, IBM-DYNAMIC.
            IConnection connection = _emulator.IsOversize
                ? new Tn3270Connection("127.0.0.1", port, _emulator.TerminalType)
                : ConnectionFactory.CreateConnection(new ConnectionFactory.ConnectionParameters
                {
                    Protocol = ConnectionFactory.ProtocolType.TN3270,
                    Host = "127.0.0.1",
                    Port = port,
                    EmulatorType = "IBM-3278-" + _model.ToString(CultureInfo.InvariantCulture),
                });
            connection.DataReceived += _ => Interlocked.Increment(ref _recordsReceived);
            return _session.ConnectAsync(connection, Xunit.TestContext.Current.CancellationToken);
        }

        public async Task SettleAsync(int recordsSent)
        {
            // The connection hands each record to the session after the telnet layer has
            // answered the timing mark (Tn3270Connection raises its events after Feed), so the
            // count is awaited first, then the session pump is flushed.
            var clock = Stopwatch.StartNew();
            while (Volatile.Read(ref _recordsReceived) < recordsSent)
            {
                if (clock.ElapsedMilliseconds > HostStreamReplay.TimeoutMs)
                {
                    throw new Xunit.Sdk.XunitException("RetroTerm handed up " + _recordsReceived + " records of the " + recordsSent + " sent.");
                }

                await Task.Delay(5);
            }

            await _session.FlushAsync();
        }

        public async Task TypeAsync(string text)
        {
            await _session.SendInputAsync(text);
            await _session.FlushAsync();
        }

        public async Task PressAsync(string key)
        {
            NamedKeyResult result = await _session.RunOnSessionThreadAsync(() => _emulator.PressNamedKey(key, out _));
            if (result != NamedKeyResult.Pressed)
            {
                throw new Xunit.Sdk.XunitException("RetroTerm did not press " + key + ": " + result);
            }

            await _session.FlushAsync();
        }

        public Task AidFinishedAsync() => Task.CompletedTask;

        public Task StartTransferAsync(TransferLine transfer)
        {
            _transferLine = transfer;
            _transferPath = TransferFile.NewPath();
            if (transfer.Upload)
            {
                File.WriteAllBytes(_transferPath, transfer.File);
            }

            var args = new RetroTerm.Core.Commands.CommandArgs().Set("path", _transferPath).Set("dataset", transfer.DataSet)
                .Set("mode", transfer.Mode).Set("options", transfer.Options).Set("timeout", HostStreamReplay.TimeoutMs.ToString(CultureInfo.InvariantCulture))
                .Set("overwrite", "yes");
            RetroTerm.Core.Commands.ISessionCommand command = transfer.Upload
                ? new RetroTerm.Core.Commands.Builtin.HostSendCommand()
                : new RetroTerm.Core.Commands.Builtin.HostReceiveCommand();
            _transfer = command.ExecuteAsync(_session, args, Xunit.TestContext.Current.CancellationToken);
            return Task.CompletedTask;
        }

        public async Task<string> FinishTransferAsync()
        {
            try
            {
                RetroTerm.Core.Commands.CommandResult result = await _transfer!;
                if (!result.Success)
                {
                    throw new Xunit.Sdk.XunitException("RetroTerm's " + (_transferLine!.Upload ? "HOSTSEND" : "HOSTRECEIVE") + " failed: " + result.Error);
                }

                return TransferFile.Outcome(_transferLine!, _transferPath);
            }
            finally
            {
                _transfer = null;
                TransferFile.Delete(_transferPath);
            }
        }

        public async Task<OracleScreen> ReadAsync()
        {
            ScreenSnapshot snapshot = await _session.ReadScreenAsync(stripTrailingBlanks: false);
            return await _session.RunOnSessionThreadAsync(() =>
            {
                Display3270 display = _emulator.Display;
                int size = display.Size;
                var codes = new byte[size];
                var fields = new bool[size];
                var ge = new bool[size];
                var highlights = new byte[size];
                var sets = new byte[size];
                for (int a = 0; a < size; a++)
                {
                    codes[a] = display.GetByte(a);
                    fields[a] = display.IsFieldAttribute(a);
                    ge[a] = !fields[a] && display.IsGraphicEscape(a);
                    highlights[a] = (byte)((fields[a] ? display.GetFieldHighlight(a) : display.GetCharacterHighlight(a)) & 0x0F);

                    // The character's own set, or else its field's (GA23-0059-4 p. 4-19), as the
                    // emulator picks it when it draws (Ibm3270Emulator, the cell builder). A field
                    // attribute position is shown blank and has no set of its own.
                    if (!fields[a])
                    {
                        int fa = display.GetFieldAttributeFor(a);
                        sets[a] = display.GetCharacterCharacterSet(a);
                        if (sets[a] == 0 && fa >= 0)
                        {
                            sets[a] = display.GetFieldCharacterSet(fa);
                        }
                    }
                }

                return new OracleScreen(display.Rows, display.Columns, snapshot.Text.Split('\n'), display.CursorAddress,
                    display.Lock != KeyboardLock.None, codes, fields, ge, highlights, sets);
            });
        }

        public async ValueTask DisposeAsync()
        {
            await _session.DisconnectAsync();
            _session.Dispose();
        }
    }

    /// <summary>
    /// s3270, the window-less wc3270, as the reference: an outside 3270 that is RUN, never
    /// copied (the clean-room rule). Started as a 3278 of the recording's model, with "N:" (plain
    /// TN3270, no TN3270E) as the recording client was.
    /// </summary>
    /// <remarks>
    /// <para>
    /// unlockDelay is turned off. With it on, x3270 holds the keyboard locked for 350 ms after a
    /// host write that unlocks it, a pause for a person's eyes that is not part of the data
    /// stream; RetroTerm has nothing like it, and the replay reads the screen at once.
    /// </para>
    /// <para>
    /// The process is ours: started here and ended by its own handle in DisposeAsync, never by
    /// name.
    /// </para>
    /// </remarks>
    internal sealed class S3270OracleClient : IOracleClient
    {
        private readonly Process _process;
        private readonly SemaphoreSlim _one = new SemaphoreSlim(1);
        private Task? _connect;

        // An AID key still waiting for its "ok". s3270 answers Enter(), Clear(), PF() and PA()
        // only once the host has written back and the keyboard is unlocked, and the replay host
        // sends that write only after the driver goes on, so the driver must not wait here
        // (found 23 November 2026: waiting deadlocked the first run). It is awaited in
        // AidFinishedAsync, after the host write that restores the keyboard.
        private Task? _aid;

        // The Transfer() running, which s3270 answers only when the transfer has ended, and its
        // PC file.
        private Task? _transfer;
        private TransferLine? _transferLine;
        private string _transferPath = string.Empty;

        private S3270OracleClient(Process process)
        {
            _process = process;
        }

        public string Name => "s3270";

        /// <summary>
        /// Gets the process id, for the report and for cleaning up.
        /// </summary>
        public int ProcessId => _process.Id;

        public static S3270OracleClient Start(HostRecording recording)
        {
            int model = recording.Model;
            string exe = S3270Path();
            var start = new ProcessStartInfo(exe)
            {
                RedirectStandardInput = true,
                RedirectStandardOutput = true,
                StandardInputEncoding = new System.Text.UTF8Encoding(false),
                StandardOutputEncoding = new System.Text.UTF8Encoding(false),
                UseShellExecute = false,
                CreateNoWindow = true,
            };

            // -utf8 and -codepage cp037, as Hercules\S3270Terminal starts it and for the same
            // reasons. Without -utf8, Ascii() writes every character past ASCII in the Windows
            // ANSI code page or as '?', so the code page 310 characters TERMTEST draws under
            // SA(character set X'F1') came back as '?' and '+' while the buffer codes, Graphic
            // Escape and character set agreed (found 24 November 2026 on the termtest recording).
            // Without -codepage cp037, s3270 uses its "bracket" table, not code page 37.
            start.ArgumentList.Add("-utf8");
            start.ArgumentList.Add("-codepage");
            start.ArgumentList.Add("cp037");
            start.ArgumentList.Add("-model");
            start.ArgumentList.Add("3278-" + model.ToString(CultureInfo.InvariantCulture));
            if (recording.OversizeColumns > 0)
            {
                start.ArgumentList.Add("-oversize");
                start.ArgumentList.Add(recording.OversizeColumns.ToString(CultureInfo.InvariantCulture) + "x"
                    + recording.OversizeRows.ToString(CultureInfo.InvariantCulture));
            }

            start.ArgumentList.Add("-xrm");
            start.ArgumentList.Add("s3270.unlockDelay: false");
            Process process = Process.Start(start) ?? throw new Xunit.Sdk.XunitException("s3270 did not start: " + exe);
            return new S3270OracleClient(process);
        }

        /// <summary>
        /// Where s3270.exe is: the "s3270" entry of %USERPROFILE%\.retroterm\tk5-tests.json, the
        /// same file the live TK5 tests read. Fails, naming what is missing, when it is not there;
        /// it never skips (a test that quietly does nothing reads as a pass).
        /// </summary>
        /// <returns>
        /// The full path.
        /// </returns>
        public static string S3270Path()
        {
            string json = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".retroterm", "tk5-tests.json");
            const string Need = " The offline 3270 oracle tests (Category Oracle) run s3270, the window-less wc3270 from x3270.org; " +
                "put its path in the \"s3270\" entry of that file, or leave Category=Oracle out of the run.";
            if (!File.Exists(json))
            {
                throw new Xunit.Sdk.XunitException("s3270 is needed and " + json + " does not exist." + Need);
            }

            using JsonDocument document = JsonDocument.Parse(File.ReadAllText(json));
            if (!document.RootElement.TryGetProperty("s3270", out JsonElement entry) || string.IsNullOrEmpty(entry.GetString()))
            {
                throw new Xunit.Sdk.XunitException("s3270 is needed and " + json + " has no \"s3270\" entry." + Need);
            }

            string exe = entry.GetString()!;
            if (!File.Exists(exe))
            {
                throw new Xunit.Sdk.XunitException("s3270 is needed and is not at " + exe + " (the \"s3270\" entry of " + json + ")." + Need);
            }

            return exe;
        }

        public Task ConnectAsync(int port)
        {
            _connect = RunAsync("Connect(N:127.0.0.1:" + port.ToString(CultureInfo.InvariantCulture) + ")");
            return Task.CompletedTask;
        }

        public async Task SettleAsync(int recordsSent)
        {
            // s3270 answered the timing mark after it had processed every byte before it, all on
            // one thread, so nothing is left to wait for, except the Connect command still
            // waiting for its answer the first time.
            if (_connect != null)
            {
                await _connect;
                _connect = null;
            }
        }

        public Task TypeAsync(string text) => RunAsync("String(\"" + text.Replace("\\", "\\\\").Replace("\"", "\\\"") + "\")");

        public Task PressAsync(string key)
        {
            string k = key.ToUpperInvariant();
            if (k.StartsWith("PF", StringComparison.Ordinal))
            {
                return StartAid("PF(" + k.Substring(2) + ")");
            }

            if (k.StartsWith("PA", StringComparison.Ordinal))
            {
                return StartAid("PA(" + k.Substring(2) + ")");
            }

            switch (k)
            {
                case "ENTER": return StartAid("Enter()");
                case "CLEAR": return StartAid("Clear()");
                case "RESET": return RunAsync("Reset()");
                case "TAB": return RunAsync("Tab()");
                case "BACKTAB": return RunAsync("BackTab()");
                case "HOME": return RunAsync("Home()");
                case "ERASEEOF": return RunAsync("EraseEOF()");
                case "NEWLINE": return RunAsync("Newline()");
                default: throw new Xunit.Sdk.XunitException("S3270OracleClient has no mapping for key " + key);
            }
        }

        public async Task AidFinishedAsync()
        {
            if (_aid != null)
            {
                Task aid = _aid;
                _aid = null;
                await aid;
            }
        }

        public async Task StartTransferAsync(TransferLine transfer)
        {
            _transferLine = transfer;
            _transferPath = TransferFile.NewPath();
            if (transfer.Upload)
            {
                File.WriteAllBytes(_transferPath, transfer.File);
            }

            // x3270's own file transfer, as its user starts it (the Transfer action of the x3270
            // scripting manual): it types IND$FILE PUT or GET itself. Host=tso and the mode as
            // recorded; everything else is s3270's default. Not awaited, as an AID is not: the
            // answer comes only when the transfer has ended, which needs the replay's host records.
            string command = "Transfer(Direction=" + (transfer.Upload ? "send" : "receive") +
                ",HostFile=" + transfer.DataSet + ",\"LocalFile=" + _transferPath.Replace('\\', '/') + "\"" +
                ",Host=tso,Mode=" + transfer.Mode + ",Exist=replace,BufferSize=" + S3270BufferSize.ToString(CultureInfo.InvariantCulture) +
                TransferKeywords(transfer.Options) + ")";
            await AidFinishedAsync();
            _transfer = RunAsync(command);
            await Task.Yield();
        }

        // The DFT buffer size s3270 is given, chosen so its upload blocks have the layout of the
        // recording client's. RetroTerm says LIMIN 16384 (Ibm3270Emulator.FileTransferBufferSize)
        // and fills each upload field to LIMIN - 1: AID X'88' plus a 16383-byte field, 16367 data
        // bytes. s3270 fills BufferSize - 27 data bytes (measured on TK5 24 November 2026: 16357 at
        // 16384, 32612 at 32639, 32740 at 32767; x3270 Common/ft_dft.c "5 bytes less than we're
        // allowed"). Both stay within LIMIN, which counts the structured field bytes after the AID
        // (GA23-0059-4 p. 6-37), so neither is wrong; but the recorded host asks for one Get per
        // block, so a client with smaller blocks runs out of Gets and the replay cannot go on. At
        // 16394, s3270 fills 16367 data bytes, as RetroTerm does, and every byte of every block is
        // compared. The host's download blocks (at most 16384, the recorded LIMOUT) fit too. Not
        // compared, as everywhere: the query reply, where s3270 then says 16394.
        private const int S3270BufferSize = 16384 + 10;

        // The host options of a transfer line as the Transfer action's own keywords, so s3270
        // types them itself: RECFM(F|V|U), LRECL(n) and BLKSIZE(n), the TSO options of
        // IND-FILE-TRANSFER.md section 2. Any other option is refused by name rather than dropped.
        private static string TransferKeywords(string options)
        {
            if (options.Length == 0)
            {
                return string.Empty;
            }

            var keywords = new System.Text.StringBuilder();
            string[] words = options.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            for (int i = 0; i < words.Length; i++)
            {
                string w = words[i].ToUpperInvariant();
                if (w == "RECFM(F)" || w == "RECFM(V)" || w == "RECFM(U)")
                {
                    keywords.Append(",Recfm=").Append(w[6] == 'F' ? "fixed" : w[6] == 'V' ? "variable" : "undefined");
                }
                else if (w.StartsWith("LRECL(", StringComparison.Ordinal) && w.EndsWith(')'))
                {
                    keywords.Append(",Lrecl=").Append(w, 6, w.Length - 7);
                }
                else if (w.StartsWith("BLKSIZE(", StringComparison.Ordinal) && w.EndsWith(')'))
                {
                    keywords.Append(",Blksize=").Append(w, 8, w.Length - 9);
                }
                else
                {
                    throw new Xunit.Sdk.XunitException("the s3270 oracle client has no Transfer keyword for the host option '" + words[i] + "'");
                }
            }

            return keywords.ToString();
        }

        public async Task<string> FinishTransferAsync()
        {
            try
            {
                await _transfer!;
                return TransferFile.Outcome(_transferLine!, _transferPath);
            }
            finally
            {
                _transfer = null;
                TransferFile.Delete(_transferPath);
            }
        }

        // Sends an AID command without waiting for its answer (see _aid). The command has been
        // written to s3270's input when this returns, so the order of commands is kept.
        private async Task StartAid(string command)
        {
            await AidFinishedAsync();
            _aid = RunAsync(command);
            await Task.Yield();
        }

        public async Task<OracleScreen> ReadAsync()
        {
            List<string> text = (await RunAsync("Ascii()")).Data;
            Reply buffer = await RunAsync("ReadBuffer(Ebcdic)");
            string[] status = buffer.Status.Split(' ');
            int rows = int.Parse(status[6], CultureInfo.InvariantCulture);
            int columns = int.Parse(status[7], CultureInfo.InvariantCulture);
            int size = rows * columns;
            var codes = new byte[size];
            var fields = new bool[size];
            var ge = new bool[size];
            var highlights = new byte[size];

            // The running character highlight: SA(...) is printed only where it changes and is
            // never reset at a field (x3270 Common\task.c, the ReadBuffer loop, read 22 November
            // 2026 for Hercules\S3270Terminal).
            byte highlight = 0;

            // The same for the character set (43=), and the set each field gives its own
            // characters (43= in SF(...)); a position takes its own set, or else its field's.
            byte characterSet = 0;
            var ownSets = new byte[size];
            var fieldSets = new byte[size];
            int address = 0;
            for (int i = 0; i < buffer.Data.Count; i++)
            {
                string[] tokens = buffer.Data[i].Split(' ', StringSplitOptions.RemoveEmptyEntries);
                for (int t = 0; t < tokens.Length; t++)
                {
                    string token = tokens[t];
                    if (token.StartsWith("SA(", StringComparison.Ordinal))
                    {
                        highlight = HighlightIn(token, highlight);
                        characterSet = ValueIn(token, "43=", characterSet);
                        continue;
                    }

                    if (address >= size)
                    {
                        throw new Xunit.Sdk.XunitException("s3270 ReadBuffer gave more than " + size + " positions.");
                    }

                    if (token.StartsWith("SF(", StringComparison.Ordinal))
                    {
                        fields[address] = true;
                        codes[address] = ValueIn(token, "c0=", 0);
                        highlights[address] = HighlightIn(token, 0);
                        fieldSets[address] = ValueIn(token, "43=", 0);
                    }
                    else if (token.StartsWith("GE(", StringComparison.Ordinal))
                    {
                        ge[address] = true;
                        codes[address] = byte.Parse(token.AsSpan(3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                        highlights[address] = highlight;
                        ownSets[address] = characterSet;
                    }
                    else if (token.Length == 2)
                    {
                        codes[address] = byte.Parse(token, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
                        highlights[address] = highlight;
                        ownSets[address] = characterSet;
                    }
                    else
                    {
                        // A token this reader does not know is refused by name, never guessed at.
                        throw new Xunit.Sdk.XunitException("s3270 ReadBuffer(Ebcdic) token not understood: '" + token + "'");
                    }

                    address++;
                }
            }

            if (address != size)
            {
                throw new Xunit.Sdk.XunitException("s3270 ReadBuffer gave " + address + " positions for a " + columns + "x" + rows + " screen.");
            }

            // Each position's field is the last field attribute before it, going round the end
            // of the buffer to the last one on the screen (GA23-0059-4 p. 3-3, the buffer wraps).
            var sets = new byte[size];
            int lastField = -1;
            for (int a = size - 1; a >= 0 && lastField < 0; a--)
            {
                if (fields[a])
                {
                    lastField = a;
                }
            }

            byte fieldSet = lastField >= 0 ? fieldSets[lastField] : (byte)0;
            for (int a = 0; a < size; a++)
            {
                if (fields[a])
                {
                    fieldSet = fieldSets[a];
                    continue;
                }

                sets[a] = ownSets[a] != 0 ? ownSets[a] : fieldSet;
            }

            int cursor = (int.Parse(status[8], CultureInfo.InvariantCulture) * columns) + int.Parse(status[9], CultureInfo.InvariantCulture);
            return new OracleScreen(rows, columns, text.ToArray(), cursor, status[0] != "U", codes, fields, ge, highlights, sets);
        }

        public async ValueTask DisposeAsync()
        {
            try
            {
                if (!_process.HasExited)
                {
                    await _process.StandardInput.WriteLineAsync("Quit()");
                    _process.StandardInput.Close();
                }

                if (!_process.WaitForExit(5000))
                {
                    // Ours: started above, killed by its own handle, never by name.
                    _process.Kill();
                    _process.WaitForExit(5000);
                }
            }
            catch (IOException)
            {
                // Its input was already closed because it had ended.
                if (!_process.HasExited)
                {
                    _process.Kill();
                }
            }
            finally
            {
                _process.Dispose();
                _one.Dispose();
            }
        }

        // A key=value pair in an SF(...) or SA(...) token, or the given value when it has none.
        private static byte ValueIn(string token, string key, byte otherwise)
        {
            int at = token.IndexOf(key, StringComparison.Ordinal);
            return at < 0 ? otherwise : byte.Parse(token.AsSpan(at + key.Length, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        }

        // The 41= (XA_HIGHLIGHTING) value as its low four bits, or the given value.
        private static byte HighlightIn(string token, byte otherwise)
        {
            int at = token.IndexOf("41=", StringComparison.Ordinal);
            return at < 0 ? otherwise : (byte)(byte.Parse(token.AsSpan(at + 3, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture) & 0x0F);
        }

        private async Task<Reply> RunAsync(string command)
        {
            await _one.WaitAsync();
            try
            {
                await _process.StandardInput.WriteLineAsync(command);
                await _process.StandardInput.FlushAsync();
                var reply = new Reply();
                string? previous = null;

                // Every command has a deadline: an s3270 that never answers fails the test with
                // the command's name instead of hanging the run.
                using var deadline = new CancellationTokenSource(HostStreamReplay.TimeoutMs);
                while (true)
                {
                    string? line;
                    try
                    {
                        line = await _process.StandardOutput.ReadLineAsync(deadline.Token);
                    }
                    catch (OperationCanceledException)
                    {
                        throw new Xunit.Sdk.XunitException(PasswordMask.Text("s3270 did not answer " + command + " within " + HostStreamReplay.TimeoutMs + " ms. Its output so far: " + string.Join(" | ", reply.Data)));
                    }

                    if (line == null)
                    {
                        throw new Xunit.Sdk.XunitException(PasswordMask.Text("s3270 ended during " + command));
                    }

                    if (line == "ok" || line == "error")
                    {
                        reply.Status = previous ?? string.Empty;
                        if (line == "error")
                        {
                            throw new Xunit.Sdk.XunitException(PasswordMask.Text("s3270 refused " + command + ": " + string.Join(" | ", reply.Data)));
                        }

                        return reply;
                    }

                    if (line.StartsWith("data: ", StringComparison.Ordinal))
                    {
                        reply.Data.Add(line.Substring(6));
                    }
                    else if (line == "data:")
                    {
                        reply.Data.Add(string.Empty);
                    }

                    previous = line;
                }
            }
            finally
            {
                _one.Release();
            }
        }

        private sealed class Reply
        {
            public List<string> Data { get; } = new List<string>();

            public string Status { get; set; } = string.Empty;
        }
    }

    /// <summary>
    /// The PC file of a replayed transfer: a new file under the temporary folder for each, and
    /// what the transfer gave, in one form for both clients.
    /// </summary>
    internal static class TransferFile
    {
        public static string NewPath() => Path.Combine(Path.GetTempPath(), "rtt-oracle-ft-" + Guid.NewGuid().ToString("N") + ".txt");

        public static string Outcome(TransferLine transfer, string path)
        {
            if (transfer.Upload)
            {
                return "sent";
            }

            if (!File.Exists(path))
            {
                return "received nothing: no PC file was written";
            }

            return "received " + Convert.ToHexString(File.ReadAllBytes(path));
        }

        public static void Delete(string path)
        {
            if (path.Length > 0)
            {
                File.Delete(path);
                File.Delete(path + ".part");
            }
        }
    }
}
