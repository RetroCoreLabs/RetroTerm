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
using System.Threading.Tasks;

using Xunit;

namespace RetroTerm.Tests.Oracle
{
    /// <summary>
    /// The offline 3270 oracle: a session recorded once from TK5 (Hercules\HostStreamRecorderTests)
    /// is replayed byte for byte to RetroTerm and to s3270, and after every host record the two
    /// screens are compared position by position: text, buffer codes, field attributes, Graphic
    /// Escape, highlight, cursor and keyboard lock. The records each client sent back and their
    /// telnet answers are compared too.
    /// </summary>
    /// <remarks>
    /// <para>
    /// No host is needed, only s3270 (its path is the "s3270" entry of
    /// %USERPROFILE%\.retroterm\tk5-tests.json). Category Oracle: kept out of the routine and full
    /// gates and of the GitHub run, which has no s3270, and run on its own with
    /// <c>--filter "Category=Oracle"</c>. When s3270 is missing the tests FAIL and say what is
    /// missing; they never skip.
    /// </para>
    /// <para>
    /// Both clients get the very same bytes, so nothing is masked, and every difference is a
    /// difference in how the two terminals handle the data stream.
    /// </para>
    /// <para>
    /// An IND$FILE transfer (the file-transfer recording) is started in each client by its own
    /// means: RetroTerm's HOSTSEND or HOSTRECEIVE, s3270's Transfer() action. Compared: the
    /// IND$FILE command each one types, every file transfer record each sends back (Open, Data,
    /// Get, Close and message acknowledgements, byte for byte), the bytes of the PC file each
    /// writes for a download, and the screen once the transfer has ended. Not compared: the
    /// screen during a transfer (s3270 takes no other command until Transfer() ends), and the
    /// query reply the host asks for mid-transfer, as everywhere (each terminal lists its own
    /// features, so its DDM buffer size too). The recorded file is 49 bytes, one Data record, so
    /// how a client splits a file larger than the buffer is not covered.
    /// </para>
    /// </remarks>
    [Trait("Category", "Oracle")]
    public class HostStreamOracleTests
    {
        private readonly ITestOutputHelper _output;

        public HostStreamOracleTests(ITestOutputHelper output)
        {
            _output = output;
        }

        [Theory]
        [InlineData("logon-panel")]
        [InlineData("tso-ready")]
        [InlineData("ispf-boxes")]
        [InlineData("ispf-editor")]
        [InlineData("model5")]
        [InlineData("oversize")]
        [InlineData("termtest")]
        [InlineData("ispf-3278t")]
        [InlineData("file-transfer")]
        [InlineData("file-transfer-large")]
        [InlineData("file-transfer-binary")]
        public async Task RetroTermShowsWhatS3270ShowsForTheRecordedSession(string name)
        {
            // s3270 first: a missing s3270 fails here, before anything else, by name.
            S3270OracleClient.S3270Path();
            HostRecording recording = HostRecording.Load(Path.Combine(AppContext.BaseDirectory, "Oracle", "Recordings", name + ".txt"));

            ReplayResult reference;
            S3270OracleClient s3270 = S3270OracleClient.Start(recording);
            await using (s3270)
            {
                reference = await HostStreamReplay.RunAsync(recording, s3270);
            }

            ReplayResult ours;
            await using (var retroTerm = new RetroTermOracleClient(recording))
            {
                ours = await HostStreamReplay.RunAsync(recording, retroTerm);
            }

            string report = Compare(ours, reference);
            for (int i = 0; i < ours.Screens.Count; i++)
            {
                _output.WriteLine("--- RetroTerm, " + ours.Labels[i] + ":\n" + ours.Screens[i].Text());
            }

            Assert.True(report.Length == 0, "RetroTerm and s3270 differ on the replayed '" + name + "' session:\n" + report);
        }

        [Fact]
        public void NoRecordingHoldsATk5Password()
        {
            // The passwords are read from the same private file the live tests use, and the
            // stored recordings are searched for each in every form (HostRecording.AssertHolds).
            // Without the file there is nothing to search for, which is a failure, not a pass.
            string json = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".retroterm", "tk5-tests.json");
            Assert.True(File.Exists(json), "the password check needs " + json);
            using var document = System.Text.Json.JsonDocument.Parse(File.ReadAllText(json));
            var secrets = new List<string>();
            string[] keys = { "password", "comparePassword", "jrpPassword" };
            for (int k = 0; k < keys.Length; k++)
            {
                if (document.RootElement.TryGetProperty(keys[k], out System.Text.Json.JsonElement value) && !string.IsNullOrEmpty(value.GetString()))
                {
                    secrets.Add(value.GetString()!);
                }
            }

            Assert.NotEmpty(secrets);
            string[] files = Directory.GetFiles(Path.Combine(AppContext.BaseDirectory, "Oracle", "Recordings"), "*.txt");
            Assert.Equal(11, files.Length);
            for (int i = 0; i < files.Length; i++)
            {
                HostRecording.AssertHolds(files[i], secrets.ToArray());
            }
        }

        private static string Compare(ReplayResult ours, ReplayResult reference)
        {
            var report = new StringBuilder();
            for (int i = 0; i < reference.OutOfStep.Count; i++)
            {
                report.Append("s3270 out of step with the recording: ").Append(reference.OutOfStep[i]).Append('\n');
            }

            for (int i = 0; i < ours.OutOfStep.Count; i++)
            {
                report.Append("RetroTerm out of step with the recording: ").Append(ours.OutOfStep[i]).Append('\n');
            }

            if (ours.Screens.Count != reference.Screens.Count)
            {
                report.Append("screens read: RetroTerm ").Append(ours.Screens.Count).Append(", s3270 ").Append(reference.Screens.Count).Append('\n');
            }

            int count = Math.Min(ours.Screens.Count, reference.Screens.Count);
            for (int i = 0; i < count; i++)
            {
                List<string> differences = ours.Screens[i].DifferencesFrom(reference.Screens[i], "s3270");
                for (int d = 0; d < differences.Count; d++)
                {
                    report.Append(ours.Labels[i]).Append(": ").Append(differences[d]).Append('\n');
                }
            }

            if (ours.Records.Count != reference.Records.Count)
            {
                report.Append("records sent to the host: RetroTerm ").Append(ours.Records.Count).Append(", s3270 ").Append(reference.Records.Count).Append('\n');
            }

            int records = Math.Min(ours.Records.Count, reference.Records.Count);
            for (int i = 0; i < records; i++)
            {
                string mine = TelnetUnit.Hex(ours.Records[i]);
                string theirs = TelnetUnit.Hex(WithoutS3270ExtraBlank(reference.Records[i]));

                // A query reply (AID X'88') lists the terminal's OWN features, and s3270's list is
                // a different one by design (it has partitions, RPQ names and a longer colour
                // list), so the two are not compared byte for byte; that both answered at the
                // same point is still checked by the counts and the AID. What RetroTerm's reply
                // should hold is checked against GA23-0059-4 by Ibm3270QueryReplyTests (BUGS.md
                // B15, fixed in RetroIO on 24 November 2026).
                //
                // Only a query reply: AID X'88' starts EVERY inbound structured field record, the
                // IND$FILE replies (X'D0') among them, so the first structured field's ID is read
                // too: X'81', Query Reply (AID, two length bytes, then the ID; GA23-0059-4
                // chapter 6). Until 24 November 2026 the AID alone was checked, and every file
                // transfer record went uncompared; found when a one-byte upload stayed green.
                bool bothQueryReplies = IsQueryReply(ours.Records[i]) && IsQueryReply(reference.Records[i]);
                if (mine != theirs && !bothQueryReplies)
                {
                    report.Append("record ").Append(i + 1).Append(" sent to the host:\n    RetroTerm: ").Append(mine)
                        .Append("\n    s3270:     ").Append(theirs).Append('\n');
                }
            }

            // What each IND$FILE transfer gave: the same file must reach the PC in both.
            string mineFt = string.Join(" | ", ours.Transfers);
            string theirFt = string.Join(" | ", reference.Transfers);
            if (mineFt != theirFt)
            {
                report.Append("IND$FILE transfers:\n    RetroTerm: ").Append(mineFt).Append("\n    s3270:     ").Append(theirFt).Append('\n');
            }

            // The timing-mark answers are the replay's own and not compared.
            List<string> mineTelnet = WithoutTimingMarks(ours.Telnet);
            List<string> theirTelnet = WithoutTimingMarks(reference.Telnet);
            string a = string.Join(" | ", mineTelnet);
            string b = string.Join(" | ", theirTelnet);
            if (a != b)
            {
                report.Append("telnet sent to the host:\n    RetroTerm: ").Append(a).Append("\n    s3270:     ").Append(b).Append('\n');
            }

            // Masked like every print of what a client sent (see PasswordMask). The records were
            // compared above unmasked; only the printed report is masked.
            return PasswordMask.Text(report.ToString());
        }

        // "IND$FILE " in EBCDIC (code page 037).
        private static readonly byte[] IndFileWord = { 0xC9, 0xD5, 0xC4, 0x5B, 0xC6, 0xC9, 0xD3, 0xC5, 0x40 };

        // The 3270 address code table: the byte that carries each six-bit value in a 12-bit
        // buffer address (GA23-0059-4, Figure D-1).
        private static readonly byte[] AddressCodes =
        {
            0x40, 0xC1, 0xC2, 0xC3, 0xC4, 0xC5, 0xC6, 0xC7, 0xC8, 0xC9, 0x4A, 0x4B, 0x4C, 0x4D, 0x4E, 0x4F,
            0x50, 0xD1, 0xD2, 0xD3, 0xD4, 0xD5, 0xD6, 0xD7, 0xD8, 0xD9, 0x5A, 0x5B, 0x5C, 0x5D, 0x5E, 0x5F,
            0x60, 0x61, 0xE2, 0xE3, 0xE4, 0xE5, 0xE6, 0xE7, 0xE8, 0xE9, 0x6A, 0x6B, 0x6C, 0x6D, 0x6E, 0x6F,
            0xF0, 0xF1, 0xF2, 0xF3, 0xF4, 0xF5, 0xF6, 0xF7, 0xF8, 0xF9, 0x7A, 0x7B, 0x7C, 0x7D, 0x7E, 0x7F,
        };

        /// <summary>
        /// Takes out the one blank s3270 types too many in a binary IND$FILE command on TSO, and
        /// moves its cursor back by that one position. Every other record is returned as it is.
        /// </summary>
        /// <remarks>
        /// <para>
        /// Why (Ronny's decision on BUGS.md B23, 1 December 2026): x3270's Common/ft.c, function
        /// ft_go, writes "PUT/GET", the data set name and an opening bracket joined by blanks, and on
        /// TSO the bracket is an empty word. So a blank always follows the name. In ASCII mode the
        /// word ASCII fills it; in binary mode nothing does, which gives two blanks before the next
        /// option on a PUT and a trailing blank on a GET. RetroTerm writes one blank between
        /// operands, as IND-FILE-TRANSFER.md section 2 gives the syntax, and TK5 accepts it.
        /// </para>
        /// <para>
        /// Only that exact shape is changed: an Enter record (AID X'7D') whose typed text starts
        /// "IND$FILE PUT " or "IND$FILE GET ", where the name is followed by two blanks or by one
        /// blank that ends the record. Anything else, including any other extra blank, still
        /// fails the comparison.
        /// </para>
        /// </remarks>
        /// <param name="record">
        /// A record s3270 sent to the host.
        /// </param>
        /// <returns>
        /// The record with that one blank removed, or the same record.
        /// </returns>
        private static byte[] WithoutS3270ExtraBlank(byte[] record)
        {
            // AID, two cursor address bytes, then SBA X'11' and two address bytes.
            const int text = 6;
            if (record.Length < text + IndFileWord.Length + 4 || record[0] != 0x7D || record[3] != 0x11)
            {
                return record;
            }

            for (int k = 0; k < IndFileWord.Length; k++)
            {
                if (record[text + k] != IndFileWord[k])
                {
                    return record;
                }
            }

            int verb = text + IndFileWord.Length;
            bool put = record[verb] == 0xD7 && record[verb + 1] == 0xE4 && record[verb + 2] == 0xE3;
            bool get = record[verb] == 0xC7 && record[verb + 1] == 0xC5 && record[verb + 2] == 0xE3;
            if ((!put && !get) || record[verb + 3] != 0x40)
            {
                return record;
            }

            int end = record.Length;
            if (end >= 2 && record[end - 2] == 0xFF && record[end - 1] == 0xEF)
            {
                end -= 2;
            }

            int name = verb + 4;
            int after = name;
            while (after < end && record[after] != 0x40)
            {
                after++;
            }

            if (after == name || after >= end)
            {
                return record;
            }

            bool twoBlanks = after + 1 < end && record[after + 1] == 0x40 && (after + 2 >= end || record[after + 2] != 0x40);
            bool trailingBlank = after + 1 == end;
            if (!twoBlanks && !trailingBlank)
            {
                return record;
            }

            // The cursor: only the 12-bit form (top two bits of the first byte set) is handled;
            // a 14-bit address is left alone, and the comparison then fails as it should.
            if ((record[1] & 0xC0) == 0)
            {
                return record;
            }

            int cursor = ((record[1] & 0x3F) << 6) | (record[2] & 0x3F);
            if (cursor == 0)
            {
                return record;
            }

            cursor--;
            var fixedRecord = new byte[record.Length - 1];
            Array.Copy(record, 0, fixedRecord, 0, after);
            Array.Copy(record, after + 1, fixedRecord, after, record.Length - after - 1);
            fixedRecord[1] = AddressCodes[(cursor >> 6) & 0x3F];
            fixedRecord[2] = AddressCodes[cursor & 0x3F];
            return fixedRecord;
        }

        // AID X'88' (structured field) and a first structured field of ID X'81', Query Reply.
        private static bool IsQueryReply(byte[] record) => record.Length >= 4 && record[0] == 0x88 && record[3] == 0x81;

        private static List<string> WithoutTimingMarks(List<string> units)
        {
            var kept = new List<string>(units.Count);
            for (int i = 0; i < units.Count; i++)
            {
                if (units[i] != "FF FC 06" && units[i] != "FF FB 06")
                {
                    kept.Add(units[i]);
                }
            }

            return kept;
        }
    }
}
