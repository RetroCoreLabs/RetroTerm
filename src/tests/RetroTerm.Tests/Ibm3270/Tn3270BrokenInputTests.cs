//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// Options the 3270 client does not perform are refused, and broken TN3270E input is said and
    /// dropped, never shown and never a crash (docs\PLAN.md, Phase 2).
    /// </summary>
    /// <remarks>
    /// Refusing is always allowed in telnet: RFC 854 page 2, "the receiver ... may reject the
    /// request"; RFC 1576 section 3 lists what a tn3270 client agrees to (TERMINAL-TYPE, BINARY,
    /// EOR). The bytes are the RFCs' option codes: ECHO 1 (RFC 857), TIMING-MARK 6 (RFC 860),
    /// NAWS 31 (RFC 1073), TN3270E 40 (RFC 2355).
    /// </remarks>
    public class Tn3270BrokenInputTests
    {
        private static (Tn3270Protocol P, List<byte> Wire, List<byte[]> Records, List<string> Errors) Create(bool plainOnly = false)
        {
            var wire = new List<byte>();
            var records = new List<byte[]>();
            var errors = new List<string>();
            var p = new Tn3270Protocol(bytes => wire.AddRange(bytes.ToArray()), Tn3270Protocol.DefaultTerminalType, null, plainOnly);
            p.RecordReceived += r => records.Add(r.ToArray());
            p.ProtocolError += errors.Add;
            return (p, wire, records, errors);
        }

        private static byte[] Hex(string text) => Convert.FromHexString(text.Replace(" ", string.Empty, StringComparison.Ordinal));

        // DO TN3270E, SEND DEVICE-TYPE, DEVICE-TYPE IS IBM-3278-2-E CONNECT TCP00034, FUNCTIONS IS
        // (none): basic TN3270E in force (the exchange Tn3270ProtocolTests checks byte for byte).
        private static readonly byte[] Tn3270EAgreed = Hex(
            "FF FD 28 FF FA 28 08 02 FF F0"
            + "FF FA 28 02 04 49424D2D333237382D322D45 01 5443503030303334 FF F0"
            + "FF FA 28 03 04 FF F0");

        [Theory]
        [InlineData("FF FD 1F", "FF FC 1F")] // DO NAWS -> WONT NAWS
        [InlineData("FF FD 06", "FF FC 06")] // DO TIMING-MARK -> WONT TIMING-MARK
        [InlineData("FF FB 01", "FF FE 01")] // WILL ECHO -> DONT ECHO
        public void AnOptionThe3270DoesNotPerformIsRefusedOnce(string host, string answer)
        {
            var (p, wire, _, errors) = Create();

            p.Feed(Hex(host));
            Assert.Equal(answer, Convert.ToHexString(wire.ToArray()).Insert(4, " ").Insert(2, " "));

            // Asked again, refused again, one answer per request (RFC 1143 state NO): no loop.
            wire.Clear();
            p.Feed(Hex(host));
            Assert.Equal(3, wire.Count);
            Assert.Empty(errors);
        }

        [Fact]
        public void RefusedOptionsDoNotStopThe3270Handshake()
        {
            var (p, _, records, _) = Create();

            p.Feed(Hex("FF FD 1F FF FB 01 FF FD 06"));
            p.Feed(Hex("FF FD 18 FF FA 18 01 FF F0 FF FB 00 FF FD 00 FF FB 19 FF FD 19 F5 42 FF EF"));

            Assert.True(p.In3270Mode);
            Assert.Single(records);
        }

        [Theory]
        [InlineData("FF EF")]
        [InlineData("00 FF EF")]
        [InlineData("00 00 00 00 FF EF")]
        public void ATn3270ERecordShorterThanItsHeaderIsSaidAndNotShown(string record)
        {
            var (p, _, records, errors) = Create();
            p.Feed(Tn3270EAgreed);
            Assert.True(p.InTn3270E);

            p.Feed(Hex(record));

            Assert.Empty(records);
            Assert.Contains("shorter than its 5-byte header", Assert.Single(errors), StringComparison.Ordinal);

            // The next good record still comes through.
            p.Feed(Hex("00 00 00 00 00 F5 42 FF EF"));
            Assert.Single(records);
        }

        [Fact]
        public void AnUnknownTn3270EDataTypeIsSaidAndNotShown()
        {
            var (p, _, records, errors) = Create();
            p.Feed(Tn3270EAgreed);

            // X'09' is not a DATA-TYPE in RFC 2355 section 8.1.1 (they end at X'08', PRINT-EOJ).
            p.Feed(Hex("09 00 00 00 00 F5 42 FF EF"));

            Assert.Empty(records);
            Assert.Contains("data type 9 is not handled", Assert.Single(errors), StringComparison.Ordinal);
        }

        [Fact]
        public void ATn3270ESubnegotiationSplitInsideItsIacSeEndsTheSame()
        {
            // Every cut of the whole exchange, including between the IAC and the SE that end a
            // subnegotiation, gives the same answer and the same agreement as one read.
            var (whole, wholeWire, _, _) = Create();
            whole.Feed(Tn3270EAgreed);
            string expected = Convert.ToHexString(wholeWire.ToArray());

            for (int cut = 1; cut < Tn3270EAgreed.Length; cut++)
            {
                var (p, wire, _, errors) = Create();
                p.Feed(Tn3270EAgreed.AsSpan(0, cut));
                p.Feed(Tn3270EAgreed.AsSpan(cut));
                Assert.Equal(expected, Convert.ToHexString(wire.ToArray()));
                Assert.True(p.InTn3270E, "cut at " + cut);
                Assert.Empty(errors);
            }
        }

        [Fact]
        public void AnUnknownTn3270ESubnegotiationIsSaidAndNotAnswered()
        {
            var (p, wire, _, errors) = Create();
            p.Feed(Hex("FF FD 28"));
            wire.Clear();

            p.Feed(Hex("FF FA 28 FF F0 FF FA 28 07 FF F0"));

            Assert.Empty(wire);
            Assert.Equal(2, errors.Count);
        }

        [Fact]
        public void ATn3270ESubnegotiationAfterWontIsNotAnswered()
        {
            // RFC 855: subnegotiation only once both sides agreed to the option. With plain TN3270
            // only, the client said WONT TN3270E; a host that sends SEND DEVICE-TYPE anyway must
            // not get a DEVICE-TYPE REQUEST back.
            var (p, wire, _, errors) = Create(plainOnly: true);
            p.Feed(Hex("FF FD 28"));
            wire.Clear();

            p.Feed(Hex("FF FA 28 08 02 FF F0"));

            Assert.Empty(wire);
            Assert.Contains("while that option is off", Assert.Single(errors), StringComparison.Ordinal);
        }

        [Fact]
        public void TerminalTypeSendBeforeDoTerminalTypeIsNotAnswered()
        {
            var (p, wire, _, errors) = Create();

            p.Feed(Hex("FF FA 18 01 FF F0"));

            Assert.Empty(wire);
            Assert.Single(errors);
        }
    }
}
