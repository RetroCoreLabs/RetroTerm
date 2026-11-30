//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.IO;
using System.Text;
using System.Threading.Tasks;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Session;
using RetroTerm.Ibm3270;
using RetroTerm.Tests.TDV;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// HOSTSEND and HOSTRECEIVE (IND$FILE) through a real session, with the host's side played from
    /// the records TK5 sent on 23 November 2026 (the guide 08 live test, Scenario08FileTransferTests).
    /// </summary>
    public class HostFileTransferCommandTests
    {
        // EW, WCC restore, SF protected "NAME", SF unprotected, IC: an input field from address 6
        // to the end of the screen, the cursor at its start.
        internal static readonly byte[] Screen =
        {
            Command3270.EraseWrite, 0x02,
            Order3270.StartField, 0x60, 0xD5, 0xC1, 0xD4, 0xC5,
            Order3270.StartField, 0x40,
            Order3270.InsertCursor,
        };

        // EW, WCC restore, READY on row 0, then on row 1 (address 80) SF unprotected, five
        // blanks, SF protected, IC at address 81: TSO at READY, but an input field only five
        // characters long. Since 28 November 2026 HOSTSEND refuses anything but READY first, so
        // the field-length check needs a READY screen to be reached at all.
        private static readonly byte[] ShortField =
        {
            Command3270.EraseWrite, 0x02,
            Order3270.SetBufferAddress, 0x40, 0x40, 0xD9, 0xC5, 0xC1, 0xC4, 0xE8,
            Order3270.SetBufferAddress, 0xC1, 0x50,
            Order3270.StartField, 0x40, 0x40, 0x40, 0x40, 0x40, 0x40,
            Order3270.StartField, 0x60,
            Order3270.SetBufferAddress, 0xC1, 0x51,
            Order3270.InsertCursor,
        };

        internal static async Task<(TerminalSession Session, InMemoryConnection Connection, Ibm3270Emulator Emulator)> Open(byte[] screen)
        {
            var emulator = new Ibm3270Emulator();
            var session = new TerminalSession(emulator, "Test");
            var connection = new InMemoryConnection();
            await session.ConnectAsync(connection, TestContext.Current.CancellationToken);
            connection.SimulateReceive(screen);
            await session.FlushAsync();
            return (session, connection, emulator);
        }

        internal static byte[] Hex(string text)
        {
            string[] parts = text.Split(' ');
            byte[] bytes = new byte[parts.Length];
            for (int i = 0; i < parts.Length; i++)
            {
                bytes[i] = Convert.ToByte(parts[i], 16);
            }

            return bytes;
        }

        // TK5's records for "IND$FILE PUT RTTFT.TEXT ASCII CRLF" after our Enter: Read Partition
        // Query, Open FT:DATA (upload), Set Cursor + Get twice (one record, then end of file),
        // Close, Open FT:MSG, the TRANS03 message (85 bytes: text, '$', blanks), then READY.
        internal static byte[][] Tk5Upload()
        {
            byte[] head = Hex("F3 00 06 40 00 F1 C2 00 0A D0 47 11 01 05 00 80 00 00 5F D0 47 04 C0 80 61 00 5A");
            byte[] message = new byte[head.Length + 85];
            head.CopyTo(message, 0);
            byte[] text = Encoding.ASCII.GetBytes("TRANS03   File transfer complete$");
            text.CopyTo(message, head.Length);
            for (int i = head.Length + text.Length; i < message.Length; i++)
            {
                message[i] = 0x20;
            }

            return new[]
            {
                Hex("F5 C3 13"),
                Hex("F3 00 05 01 FF 02"),
                Hex("F3 00 06 40 00 F1 C2 00 29 D0 00 12 01 06 01 01 04 03 0A 0A 00 01 00 00 00 00 01 00 50 05 52 03 F0 08 06 27 04 3F EF 03 09 46 54 3A 44 41 54 41"),
                Hex("F3 00 06 40 00 F1 C2 00 0F D0 45 11 01 05 00 06 00 09 05 01 03 00 00 09 D0 46 11 01 04 00 80"),
                Hex("F3 00 06 40 00 F1 C2 00 0F D0 45 11 01 05 00 06 00 09 05 01 03 00 00 09 D0 46 11 01 04 00 80"),
                Hex("F3 00 06 40 00 F1 C2 00 05 D0 41 12"),
                Hex("F3 00 06 40 00 F1 C2 00 23 D0 00 12 01 06 01 01 04 03 0A 0A 00 00 00 00 11 01 01 00 50 05 52 03 F0 03 09 46 54 3A 4D 53 47 20"),
                message,
                Hex("F5 C3 11 5D 7F 1D 40 11 40 40 1D C8 D9 C5 C1 C4 E8 40 1D 40 11 C1 50 13"),
            };
        }

        [Fact]
        public async Task HostSendTypesTheCommandAndEndsOnTheHostsMessage()
        {
            var (session, connection, _) = await Open(HostFilesTests.Ready);
            string path = Path.Combine(Path.GetTempPath(), "rtt-hostsend-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(path, "HELLO\r\n", Encoding.ASCII);
            try
            {
                Task<CommandResult> run = new HostSendCommand().ExecuteAsync(session,
                    new CommandArgs().Set("path", path).Set("dataset", "RTTFT.TEXT").Set("mode", "ascii").Set("options", "").Set("timeout", "10000").Set("overwrite", "yes"),
                    TestContext.Current.CancellationToken);
                await HostFilesTests.WaitForSentAsync(connection, 1);

                // Enter with the command typed into the field: AID 7D, the cursor, then SBA to
                // address 8 (the input field after "READY " on the READY screen) and
                // "IND$FILE PUT RTTFT.TEXT ASCII CRLF" in EBCDIC.
                byte[] enter = connection.GetSentData()[0];
                Assert.Equal(0x7D, enter[0]);
                Assert.Equal(Hex("11 40 C8 C9 D5 C4 5B C6 C9 D3 C5 40 D7 E4 E3 40 D9 E3 E3 C6 E3 4B E3 C5 E7 E3 40 C1 E2 C3 C9 C9 40 C3 D9 D3 C6"), enter.AsSpan(3).ToArray());

                byte[][] records = Tk5Upload();
                for (int i = 0; i < records.Length; i++)
                {
                    connection.SimulateReceive(records[i]);
                    await session.FlushAsync();
                }

                CommandResult result = await run;
                Assert.True(result.Success, result.Error);
                Assert.Equal("TRANS03   File transfer complete", result.Output);

                // The one record went up as it is on disk, bytes unchanged: in ASCII mode the
                // host translates (IND-FILE-TRANSFER.md 6.1).
                bool found = false;
                var sent = connection.GetSentData();
                for (int i = 0; i < sent.Count; i++)
                {
                    if (sent[i].Length > 4 && sent[i][3] == 0xD0 && sent[i][4] == 0x46 && sent[i][5] == 0x05)
                    {
                        Assert.Equal(Encoding.ASCII.GetBytes("HELLO\r\n"), sent[i].AsSpan(17).ToArray());
                        found = true;
                    }
                }

                var dump = new StringBuilder();
                for (int i = 0; i < sent.Count; i++)
                {
                    dump.Append('[').Append(BitConverter.ToString(sent[i], 0, Math.Min(24, sent[i].Length))).Append(']');
                }

                Assert.True(found, "no upload data buffer was sent: " + dump);
            }
            finally
            {
                File.Delete(path);
            }
        }

        // TK5's message record: the 85-byte TRANSxx text, '$', blanks (both directions end so).
        private static byte[] Tk5Message(string text)
        {
            byte[] head = Hex("F3 00 06 40 00 F1 C2 00 0A D0 47 11 01 05 00 80 00 00 5F D0 47 04 C0 80 61 00 5A");
            byte[] message = new byte[head.Length + 85];
            head.CopyTo(message, 0);
            byte[] bytes = Encoding.ASCII.GetBytes(text + "$");
            bytes.CopyTo(message, head.Length);
            for (int i = head.Length + bytes.Length; i < message.Length; i++)
            {
                message[i] = 0x20;
            }

            return message;
        }

        // TK5's records for "IND$FILE GET RTTFT.TEXT ASCII CRLF", 23 November 2026: Query, Open
        // FT:DATA (download, short form), one Data to Insert with both lines and their CR LF,
        // Close, Open FT:MSG, the message, READY.
        internal static byte[][] Tk5Download(string message)
        {
            return new[]
            {
                Hex("F5 C3 13"),
                Hex("F3 00 05 01 FF 02"),
                Hex("F3 00 06 40 00 F1 C2 00 23 D0 00 12 01 06 01 01 04 03 0A 0A 00 00 00 00 11 01 01 00 50 05 52 03 F0 03 09 46 54 3A 44 41 54 41"),
                Hex("F3 00 06 40 00 F1 C2 00 0A D0 47 11 01 05 00 80 00 00 36 D0 47 04 C0 80 61 00 31 48 45 4C 4C 4F 20 46 52 4F 4D 20 52 45 54 52 4F 54 45 52 4D 0D 0A 4C 49 4E 45 20 54 57 4F 20 4F 46 20 54 48 45 20 54 45 53 54 0D 0A"),
                Hex("F3 00 06 40 00 F1 C2 00 05 D0 41 12"),
                Hex("F3 00 06 40 00 F1 C2 00 23 D0 00 12 01 06 01 01 04 03 0A 0A 00 00 00 00 11 01 01 00 50 05 52 03 F0 03 09 46 54 3A 4D 53 47 20"),
                Tk5Message(message),
                Hex("F5 C3 11 5D 7F 1D 40 11 40 40 1D C8 D9 C5 C1 C4 E8 40 1D 40 11 C1 50 13"),
            };
        }

        private static async Task<CommandResult> ReceiveAsync(string path, string message)
        {
            var (session, connection, _) = await Open(HostFilesTests.Ready);
            Task<CommandResult> run = new HostReceiveCommand().ExecuteAsync(session,
                new CommandArgs().Set("path", path).Set("dataset", "RTTFT.TEXT").Set("mode", "ascii").Set("options", "").Set("timeout", "10000").Set("overwrite", "yes"),
                TestContext.Current.CancellationToken);
            await HostFilesTests.WaitForSentAsync(connection, 1);
            byte[][] records = Tk5Download(message);
            for (int i = 0; i < records.Length; i++)
            {
                connection.SimulateReceive(records[i]);
                await session.FlushAsync();
            }

            return await run;
        }

        [Fact]
        public async Task HostReceiveWritesTheFileWhenTheHostSaysComplete()
        {
            string path = Path.Combine(Path.GetTempPath(), "rtt-hostreceive-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                CommandResult result = await ReceiveAsync(path, "TRANS03   File transfer complete");

                Assert.True(result.Success, result.Error);
                Assert.Equal("HELLO FROM RETROTERM" + Environment.NewLine + "LINE TWO OF THE TEST" + Environment.NewLine, File.ReadAllText(path, Encoding.ASCII));
                Assert.False(File.Exists(path + ".part"));
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".part");
            }
        }

        [Fact]
        public async Task AFailedReceiveLeavesTheOldFileAloneAndNoPartFile()
        {
            string path = Path.Combine(Path.GetTempPath(), "rtt-hostreceive-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(path, "OLD", Encoding.ASCII);
            try
            {
                // Any message but TRANS03 or TRANS04 is a failure (IND-FILE-TRANSFER.md 3.13); the
                // data that did arrive must not replace the file that was there.
                CommandResult result = await ReceiveAsync(path, "TRANS17   Missing or incorrect TSO data set name");

                Assert.False(result.Success);
                Assert.StartsWith("TRANS17", result.Error);
                Assert.Equal("OLD", File.ReadAllText(path, Encoding.ASCII));
                Assert.False(File.Exists(path + ".part"));
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".part");
            }
        }

        [Fact]
        public async Task HostSendRefusesACommandLongerThanTheField()
        {
            var (session, connection, _) = await Open(ShortField);
            string path = Path.Combine(Path.GetTempPath(), "rtt-hostsend-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(path, "X", Encoding.ASCII);
            try
            {
                CommandResult result = await new HostSendCommand().ExecuteAsync(session,
                    new CommandArgs().Set("path", path).Set("dataset", "A").Set("mode", "ascii").Set("options", "").Set("timeout", "1000").Set("overwrite", "yes"),
                    TestContext.Current.CancellationToken);

                // A command cut off at the field's end would run on the host with another meaning
                // (IND-FILE-TRANSFER.md 2.5), so nothing is typed and nothing is sent.
                Assert.False(result.Success);
                Assert.Contains("input field holds 5", result.Error);
                Assert.Empty(connection.GetSentData());
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public async Task HostSendRefusesWhileTheKeyboardIsLocked()
        {
            var (session, connection, emulator) = await Open(HostFilesTests.Ready);
            Assert.True(emulator.HandleKey("Enter", false, false, false));
            await session.FlushAsync();
            connection.ClearSentData();
            string path = Path.Combine(Path.GetTempPath(), "rtt-hostsend-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(path, "X", Encoding.ASCII);
            try
            {
                CommandResult result = await new HostSendCommand().ExecuteAsync(session,
                    new CommandArgs().Set("path", path).Set("dataset", "A").Set("mode", "ascii").Set("options", "").Set("timeout", "1000").Set("overwrite", "yes"),
                    TestContext.Current.CancellationToken);

                Assert.False(result.Success);
                Assert.Contains("keyboard is locked", result.Error);
                Assert.Empty(connection.GetSentData());
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public async Task AnUnknownModeIsRefusedByName()
        {
            var (session, _, _) = await Open(Screen);

            CommandResult result = await new HostReceiveCommand().ExecuteAsync(session,
                new CommandArgs().Set("path", Path.Combine(Path.GetTempPath(), "x.txt")).Set("dataset", "A").Set("mode", "text").Set("options", "").Set("timeout", "1000"),
                TestContext.Current.CancellationToken);

            Assert.False(result.Success);
            Assert.Contains("mode must be ascii or binary, not 'text'", result.Error);
        }

        // HOSTSEND of a file with the given bytes, played against TK5's upload records; returns
        // the file bytes that went up in the Data buffer.
        private static async Task<byte[]> UploadedBytesAsync(byte[] content, string mode)
        {
            var (session, connection, _) = await Open(HostFilesTests.Ready);
            string path = Path.Combine(Path.GetTempPath(), "rtt-hostsend-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllBytes(path, content);
            try
            {
                Task<CommandResult> run = new HostSendCommand().ExecuteAsync(session,
                    new CommandArgs().Set("path", path).Set("dataset", "RTTFT.TEXT").Set("mode", mode).Set("options", "").Set("timeout", "10000").Set("overwrite", "yes"),
                    TestContext.Current.CancellationToken);
                await HostFilesTests.WaitForSentAsync(connection, 1);
                byte[][] records = Tk5Upload();
                for (int i = 0; i < records.Length; i++)
                {
                    connection.SimulateReceive(records[i]);
                    await session.FlushAsync();
                }

                CommandResult result = await run;
                Assert.True(result.Success, result.Error);
                var sent = connection.GetSentData();
                for (int i = 0; i < sent.Count; i++)
                {
                    if (sent[i].Length > 4 && sent[i][3] == 0xD0 && sent[i][4] == 0x46 && sent[i][5] == 0x05)
                    {
                        return sent[i].AsSpan(17).ToArray();
                    }
                }

                Assert.Fail("no upload data buffer was sent");
                return Array.Empty<byte>();
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public async Task ATextUploadSendsEveryLineEndAsCrLf()
        {
            // Bug B1 (docs\WEB3270-FILE-TRANSFER-OPTIONS.md): the host ends a record only at CR LF
            // (FTTERM p.4-53). LF-only and CR-only line ends must go up as CR LF.
            byte[] up = await UploadedBytesAsync(Encoding.ASCII.GetBytes("ONE\nTWO\rTHREE\r\n"), "ascii");

            Assert.Equal("ONE\r\nTWO\r\nTHREE\r\n", Encoding.ASCII.GetString(up));
        }

        [Fact]
        public async Task ABinaryUploadSendsTheBytesUnchanged()
        {
            byte[] up = await UploadedBytesAsync(new byte[] { 0x41, 0x0A, 0x0D, 0x42, 0x1A }, "binary");

            Assert.Equal(new byte[] { 0x41, 0x0A, 0x0D, 0x42, 0x1A }, up);
        }

        [Fact]
        public void LineEndsGoUpAsCrLfAndComeDownAsThisComputersOwn()
        {
            Assert.Equal("A\r\nB\r\n", Encoding.ASCII.GetString(HostTextLineEnds.ToHost(Encoding.ASCII.GetBytes("A\nB\r"))));
            Assert.Equal("\r\n\r\n", Encoding.ASCII.GetString(HostTextLineEnds.ToHost(Encoding.ASCII.GetBytes("\n\r\n"))));
            Assert.Equal("A\nB\n", Encoding.ASCII.GetString(HostTextLineEnds.ToPc(Encoding.ASCII.GetBytes("A\r\nB\r\n\u001A"), "\n")));
            Assert.Equal("A\r\nB", Encoding.ASCII.GetString(HostTextLineEnds.ToPc(Encoding.ASCII.GetBytes("A\r\nB\u001A\u001A"), "\r\n")));

            // A lone CR or LF coming down is data; only a 0x1A at the very end is dropped.
            Assert.Equal("A\rB\nC\u001AD", Encoding.ASCII.GetString(HostTextLineEnds.ToPc(Encoding.ASCII.GetBytes("A\rB\nC\u001AD"), "\n")));
        }

        [Fact]
        public async Task ATextDownloadIsWrittenWithThisComputersLineEndsAndNoEndOfFileByte()
        {
            // Bug B2: TK5's records with a 0x1A put after the last CR LF.
            string path = Path.Combine(Path.GetTempPath(), "rtt-hostreceive-" + Guid.NewGuid().ToString("N") + ".txt");
            try
            {
                var (session, connection, _) = await Open(HostFilesTests.Ready);
                Task<CommandResult> run = new HostReceiveCommand().ExecuteAsync(session,
                    new CommandArgs().Set("path", path).Set("dataset", "RTTFT.TEXT").Set("mode", "ascii").Set("options", "").Set("timeout", "10000").Set("overwrite", "yes"),
                    TestContext.Current.CancellationToken);
                await HostFilesTests.WaitForSentAsync(connection, 1);
                byte[][] records = Tk5Download("TRANS03   File transfer complete");
                records[3] = WithEndOfFileByte(records[3]);
                for (int i = 0; i < records.Length; i++)
                {
                    connection.SimulateReceive(records[i]);
                    await session.FlushAsync();
                }

                CommandResult result = await run;
                Assert.True(result.Success, result.Error);
                Assert.Equal("HELLO FROM RETROTERM" + Environment.NewLine + "LINE TWO OF THE TEST" + Environment.NewLine, File.ReadAllText(path, Encoding.ASCII));
            }
            finally
            {
                File.Delete(path);
                File.Delete(path + ".part");
            }
        }

        // TK5's Data to Insert record with one more data byte, 0x1A, at its end: the second
        // structured field's length (low byte at offset 18) and the data header's length (low byte
        // at offset 26) grow by one.
        private static byte[] WithEndOfFileByte(byte[] record)
        {
            byte[] longer = new byte[record.Length + 1];
            record.CopyTo(longer, 0);
            longer[record.Length] = 0x1A;
            Assert.Equal(0x36, longer[18]);
            Assert.Equal(0x31, longer[26]);
            longer[18]++;
            longer[26]++;
            return longer;
        }

        [Fact]
        public async Task HostSendAndHostReceiveCheckTheNameAsTheWindowDoes()
        {
            // Bug B4: "A B" used to go out as IND$FILE PUT A B, with B taken by TSO as an option.
            var (session, connection, _) = await Open(HostFilesTests.Ready);
            string path = Path.Combine(Path.GetTempPath(), "rtt-hostsend-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(path, "X", Encoding.ASCII);
            try
            {
                CommandResult send = await new HostSendCommand().ExecuteAsync(session,
                    new CommandArgs().Set("path", path).Set("dataset", "A B").Set("mode", "ascii").Set("options", "").Set("timeout", "1000").Set("overwrite", "yes"),
                    TestContext.Current.CancellationToken);
                CommandResult receive = await new HostReceiveCommand().ExecuteAsync(session,
                    new CommandArgs().Set("path", path + ".down").Set("dataset", "A B").Set("mode", "ascii").Set("options", "").Set("timeout", "1000"),
                    TestContext.Current.CancellationToken);

                Assert.False(send.Success);
                Assert.Equal(HostFileTransfer.CheckDataSetName("A B", out _), send.Error);
                Assert.False(receive.Success);
                Assert.Equal("A data set name has no blanks in it: A B", receive.Error);
                Assert.Empty(connection.GetSentData());
            }
            finally
            {
                File.Delete(path);
            }
        }

        [Fact]
        public void TheHostCommandIsBuiltFromTheParameters()
        {
            Assert.Equal("IND$FILE PUT HELLO.TEXT ASCII CRLF", HostFileTransfer.Command(true, "HELLO.TEXT", "ascii", ""));
            Assert.Equal("IND$FILE GET 'SYS2.JCLLIB(X)'", HostFileTransfer.Command(false, "'SYS2.JCLLIB(X)'", "binary", ""));
            Assert.Equal("IND$FILE PUT A ASCII CRLF RECFM(F) LRECL(80)", HostFileTransfer.Command(true, "A", "ascii", "RECFM(F) LRECL(80)"));
        }
    }
}
