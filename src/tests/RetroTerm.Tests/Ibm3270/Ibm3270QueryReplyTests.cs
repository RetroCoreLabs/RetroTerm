//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270;

/// <summary>
/// The Usable Area and Character Sets query replies of every 3278 model, checked byte by byte
/// against GA23-0059-4. The replies are built in RetroIO (Display3270.AppendQueryReply); these
/// tests pin what RetroTerm actually sends. See docs/spec/IBM3270/3270-DATA-STREAM.md sections
/// 9.4, 9.4a and 9.9 (BUGS.md B15, fixed in RetroIO on 24 November 2026).
/// </summary>
public class Ibm3270QueryReplyTests
{
    // Write Structured Field, Read Partition (X'01'), partition X'FF', Query (X'02') - p. 5-47.
    private static readonly byte[] Query = { Command3270.WriteStructuredField, 0x00, 0x05, 0x01, 0xFF, 0x02 };

    [Theory]
    [InlineData(2, 80, 24)]
    [InlineData(3, 80, 32)]
    [InlineData(4, 80, 43)]
    [InlineData(5, 132, 27)]
    public void TheUsableAreaIsTheAlternateScreenWithItsBufferSize(int model, int columns, int rows)
    {
        // Every model's default size is 24 x 80 and fits inside its alternate size, so the
        // alternate size is the largest number of characters the screen can show, which is what
        // W x H mean (p. 6-89: "W x H defines the maximum number of characters that can be
        // presented in the Usable Area"). No self-defining parameter follows, so the reply stops
        // after BUFFSZ (p. 6-87: XMIN to YMAX "may be omitted" when there are no self-defining
        // parameters and no variable cells).
        //
        // Changed with RetroIO 0.1.0-alpha.4 (24 November 2026), each byte checked against the page:
        // - byte 4 X'03': ADDR B'0011' "12/14/16-bit addressing allowed. This value is used to
        //   support partitions that use the 16-bit addressing" (p. 6-88) - Create Partition is
        //   built now, and its A-MODE can ask for 16-bit addressing (p. 5-11). Was X'01'.
        // - UNITS X'01' millimetres with real Xr and Yr: "X'FFFFFFFF' ... is not allowed if the
        //   device supports Load PS" (p. 6-89) - Load PS is built now. The values are RetroIO's
        //   DotDistanceX/Y defaults, x3270's canned 3279-2 numbers (an assumption RetroIO names,
        //   not a measurement of this screen). Was inches with X'FFFFFFFF'.
        // - BUFFSZ 0: "If the device supports partitions, the Alphanumeric Partitions Query Reply
        //   will define the buffer size, and the BUFFSZ parameter will be set to zero" (p. 6-90).
        //   Was the cell count.
        byte[] reply = ReplyFor(model, 0x81);

        byte[] expected =
        {
            0x00, 0x17, 0x81, 0x81,
            0x03,                                   // ADDR X'3', 12/14/16-bit (p. 6-88)
            0x00,                                   // VCP 0, matrix characters, W/H in cells
            (byte)(columns >> 8), (byte)columns,
            (byte)(rows >> 8), (byte)rows,
            0x01,                                   // UNITS millimetres (p. 6-87)
            0x00, 0x0A, 0x02, 0xE5,                 // Xr 10/741 mm (must be known with Load PS, p. 6-89)
            0x00, 0x02, 0x00, 0x6F,                 // Yr 2/111 mm
            0x09, (byte)Ibm3270Emulator.SymbolMatrixHeight(model), // AW x AH, the model's cell
            0x00, 0x00,                             // BUFFSZ 0, partitions are supported (p. 6-90)
        };
        Assert.Equal(expected, reply);
    }

    [Theory]
    [InlineData(2, 16)]
    [InlineData(3, 16)]
    [InlineData(4, 12)]
    public void TheCellIsTheModelsOwnMatrix(int model, int points)
    {
        // GA33-3056-0 p. 6-1: "3278 Models 2 and 3 have matrices of 9 points horizontally by 16
        // points vertically; 3278 Model 4 and all 3279 models have matrices of 9 points
        // horizontally by 12 points vertically." Until 29 November 2026 every model said 9 x 16,
        // so a model 4 told the host a slot four rows taller than its own.
        byte[] usable = ReplyFor(model, 0x81);
        Assert.Equal(0x09, usable[19]);
        Assert.Equal(points, usable[20]);

        byte[] sets = ReplyFor(model, 0x85);
        Assert.Equal(0x09, sets[6]);
        Assert.Equal(points, sets[7]);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    [InlineData(5)]
    public void TheBaseCharacterSetHasALocalIdForANonLoadableOneByteSet(int model)
    {
        // p. 6-26: "Nonloadable character sets will have default LCID assigned to them
        // (X'F0' to X'FE'), where: X'F0' to X'F7' = 1-byte character sets". p. 4-19 gives the
        // same range for the SA/SFE character set value, and keeps X'00' for "Default character
        // set" - a value a host sends, not an ID a set carries. RetroIO sent X'00' for the base
        // set until 24 November 2026 (BUGS.md B15, closed) and sends X'F0' now. Which of X'F0' to
        // X'F7' is not given by the manual; X'F1' is taken by the Graphic Escape set.
        byte[] reply = ReplyFor(model, 0x85);

        // Base bytes 0 to 12 (p. 6-21), then the first descriptor: SET, flags, LCID (p. 6-24).
        Assert.Equal(0x07, reply[12]);
        Assert.Equal(0x00, reply[13]);
        byte lcid = reply[15];
        Assert.True(lcid >= 0xF0 && lcid <= 0xF7, "base set local ID is X'" + lcid.ToString("X2") + "', p. 6-26 gives X'F0' to X'F7'");
        Assert.NotEqual(0xF1, lcid);
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void TheGraphicEscapeSetIsSetOneWithLocalIdF1(int model)
    {
        // p. 6-25: "The character set with device specific ID equal to X'01' is defined as the
        // alternate character page". It is non-loadable and 1-byte, so its ID is in X'F0' to
        // X'F7' (p. 6-26); X'F1' is in that range. Code page 310, character set 963.
        byte[] reply = ReplyFor(model, 0x85);

        // Since RetroIO 0.1.0-alpha.4 the six loadable sets follow (the test below), so the reply
        // is longer than base + two descriptors; the Graphic Escape descriptor is still the second.
        Assert.Equal(new byte[] { 0x01, 0x00, 0xF1, 0x03, 0xC3, 0x01, 0x36 }, reply.AsSpan(20, 7).ToArray());
    }

    [Theory]
    [InlineData(2)]
    [InlineData(5)]
    public void TheBaseSaysLoadPsAndListsSixFreeLoadableSets(int model)
    {
        // New with RetroIO 0.1.0-alpha.4, which builds Load Programmed Symbols (p. 5-18 to 5-33).
        byte[] reply = ReplyFor(model, 0x85);

        // Byte 4 (p. 6-21, 6-23): ALT X'80' (GE), LOADABLE X'20' (Load PS), EXT X'10' (the
        // extended form; "EXT can be 1 only when LOADABLE is 1"), GF X'02' ("all new
        // implementations must have the CGCSGID present and have GF set to B'1'", p. 6-23).
        // MULTID, MS and CH2 are 0: one slot size, 1-byte sets. Was X'82' before Load PS.
        Assert.Equal(0xB2, reply[4]);

        // Byte 5 bit 1 PSCS X'40': a Load PS may load symbols smaller than the slot (p. 6-23).
        Assert.Equal(0x40, reply[5]);

        // SDW x SDH, the slot size: the 9 x 16 cell (p. 6-22).
        Assert.Equal(0x09, reply[6]);
        Assert.Equal(0x10, reply[7]);

        // FORM, bit i = Load PS format type i (p. 6-24): types 1 to 6 are bits 1 to 6, X'7E' in
        // the first byte. Type 8 (vector) is not built, so bit 8 is 0.
        Assert.Equal(new byte[] { 0x7E, 0x00, 0x00, 0x00 }, reply.AsSpan(8, 4).ToArray());
        Assert.Equal(0x07, reply[12]);

        // Base and GE descriptors, then one 7-byte descriptor per loadable set.
        Assert.Equal(13 + (7 * 8), reply.Length);
        for (int i = 0; i < 6; i++)
        {
            int at = 27 + (7 * i);

            // SET = the RWS number, X'02' up (p. 6-25: X'00' base sets, X'01' the alternate page).
            Assert.Equal(0x02 + i, reply[at]);

            // LOAD X'80' and TRIPLE X'40': a loadable triple-plane set on a colour screen (p. 6-25).
            // CB 0, LCID compare (p. 5-20 makes CB a local-copy matter; RetroIO's choice).
            Assert.Equal(0xC0, reply[at + 1]);

            // LCID X'FF' "free": nothing loaded, so SA, SFE and MF cannot pick it (p. 6-25).
            Assert.Equal(0xFF, reply[at + 2]);

            // CGCSGID all zeros: "a user-defined programmed symbol set" has none (p. 6-28).
            Assert.Equal(new byte[] { 0, 0, 0, 0 }, reply.AsSpan(at + 3, 4).ToArray());
        }
    }

    // Sends a Query to a fresh 3278 of the given model and returns the one query reply with the
    // given code, length bytes included.
    private static byte[] ReplyFor(int model, byte code)
    {
        var e = new Ibm3270Emulator(model);
        var sent = new List<byte[]>();
        var errors = new List<string>();
        e.DataToSend += sent.Add;
        e.ProtocolError += errors.Add;

        e.ProcessData(Query);

        Assert.Empty(errors);
        Assert.Single(sent);
        byte[] record = sent[0];

        // AID X'88', then structured fields: 2-byte length (counting itself), X'81', code (p. 6-1).
        Assert.Equal(0x88, record[0]);
        int at = 1;
        while (at + 4 <= record.Length)
        {
            int length = (record[at] << 8) | record[at + 1];
            Assert.True(length >= 4 && at + length <= record.Length, "bad structured field length at " + at);
            if (record[at + 2] == 0x81 && record[at + 3] == code)
            {
                return record.AsSpan(at, length).ToArray();
            }

            at += length;
        }

        throw new Xunit.Sdk.XunitException("no query reply X'" + code.ToString("X2") + "'");
    }
}
