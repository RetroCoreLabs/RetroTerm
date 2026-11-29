//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Collections.Generic;

using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Commands.Builtin;
using RetroTerm.Core.Fonts;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270;

/// <summary>
/// What RetroTerm puts on its screen for the parts of the 3270 that came with RetroIO 0.1.0-alpha.4:
/// explicit partitions drawn at their viewports, a scrolled window, the cursor on line 25 when every
/// window is of zero extent, the new keyboard lock words, and programmed symbol cells. The bytes the
/// host sends are built here, each from its GA23-0059-4 page; docs/spec/IBM3270/3270-DATA-STREAM.md
/// sections 10, 13 and 15.
/// </summary>
public class Ibm3270PartitionScreenTests
{
    [Fact]
    public void EachPartitionIsDrawnAtItsViewport()
    {
        // Two partitions, each 5 rows by 80 (p. 5-11): partition 1 at screen row 0, partition 2
        // at screen row 10. Each gets its own Erase/Write in an Outbound 3270DS (p. 5-40), with
        // one character at its address 0. "The viewport shows the window ... in the corresponding
        // row and column of the viewport" (p. 2-3), so A is drawn on row 0 and B on row 10.
        var (e, errors) = Create();
        e.ProcessData(CreatePartition(1, h: 5, hv: 5, rv: 0));
        e.ProcessData(CreatePartition(2, h: 5, hv: 5, rv: 10));
        e.ProcessData(Outbound(1, Command3270.EraseWrite, 0x02, 0xC1));
        e.ProcessData(Outbound(2, Command3270.EraseWrite, 0x02, 0xC2));

        Assert.True(errors.Count == 0, string.Join("\n", errors));
        Assert.Equal('A', (char)e.Buffer.GetCell(0, 0).Codepoint);
        Assert.Equal('B', (char)e.Buffer.GetCell(10, 0).Codepoint);

        // Rows 5 to 9 are in no viewport, so nothing is shown there (p. 5-14).
        Assert.Equal(' ', (char)e.Buffer.GetCell(7, 0).Codepoint);
    }

    [Fact]
    public void TheCursorIsDrawnInTheActivePartitionAndMovesWithTheJumpKey()
    {
        // Partition 1 is active (the first one made, p. 5-10). The jump key makes the next PID
        // active (p. 2-5), and "the cursor shows at its cursor position" (p. 5-8), here partition
        // 2's address 0, which is screen row 10.
        var (e, errors) = Create();
        e.ProcessData(CreatePartition(1, h: 5, hv: 5, rv: 0));
        e.ProcessData(CreatePartition(2, h: 5, hv: 5, rv: 10));
        Assert.True(errors.Count == 0, string.Join("\n", errors));
        Assert.Equal(0, e.Cursor.Row);

        Assert.True(e.Display.JumpPartition());
        e.Refresh();

        Assert.Equal(2, e.Display.ActivePartitionId);
        Assert.Equal(10, e.Cursor.Row);
        Assert.Equal(0, e.Cursor.Column);
    }

    [Fact]
    public void AScrolledWindowIsDrawnFromItsWindowRow()
    {
        // One partition of 10 rows shown in a 3-row viewport at screen row 2, window row 4
        // (Create Partition RW, p. 5-11; vertical scrolling p. 2-3). Rows 4, 5 and 6 of the
        // presentation space hold D, E and F at column 0; the screen shows them on rows 2, 3, 4.
        var (e, errors) = Create();
        e.ProcessData(CreatePartition(1, h: 10, hv: 3, rv: 2, rw: 4));
        e.ProcessData(Outbound(1, Command3270.Write, 0x02,
            Order3270.SetBufferAddress, Address(4 * 80)[0], Address(4 * 80)[1], 0xC4,
            Order3270.SetBufferAddress, Address(5 * 80)[0], Address(5 * 80)[1], 0xC5,
            Order3270.SetBufferAddress, Address(6 * 80)[0], Address(6 * 80)[1], 0xC6,
            Order3270.SetBufferAddress, Address(5 * 80)[0], Address(5 * 80)[1], Order3270.InsertCursor));

        Assert.True(errors.Count == 0, string.Join("\n", errors));
        Assert.Equal('D', (char)e.Buffer.GetCell(2, 0).Codepoint);
        Assert.Equal('E', (char)e.Buffer.GetCell(3, 0).Codepoint);
        Assert.Equal('F', (char)e.Buffer.GetCell(4, 0).Codepoint);

        // The cursor at presentation space row 5 is on screen row 2 + (5 - 4) = 3.
        Assert.Equal(3, e.Cursor.Row);
    }

    [Fact]
    public void WithEveryWindowOfZeroExtentTheCursorIsAtTheRightEndOfLine25()
    {
        // p. 5-34: when no partition has a window of non-zero extent, "the screen cursor is placed
        // at the right-hand end of the indicator row". A partition made with HV = 0 (taken because
        // Modify Partition is supported, p. 5-10) is such a window. Line 25 is row 24 of a model 2.
        var (e, _) = Create();
        e.ProcessData(CreatePartition(1, h: 5, hv: 0, rv: 0));

        Assert.True(e.Display.CursorOnIndicatorRow);
        Assert.Equal(24, e.Cursor.Row);
        Assert.Equal(79, e.Cursor.Column);
    }

    [Fact]
    public void AnEnterFromOneOfTwoPartitionsIsReportedAsThisPartitionWaiting()
    {
        // PWAIT: "PWAIT is used when there is more than one partition" (p. 3-20). Line 25 shows
        // RetroIO's PWAIT text, and the word scripts read says the host will lift it.
        var (e, _) = Create();
        e.ProcessData(CreatePartition(1, h: 5, hv: 5, rv: 0));
        e.ProcessData(CreatePartition(2, h: 5, hv: 5, rv: 10));

        // Connected, or line 25 shows the X of no connection before any keyboard lock.
        e.ConnectionStatusChanged(RetroTerm.Core.Protocols.ConnectionStatus.Connected);
        e.Display.Attention(Aid.Enter);
        e.Refresh();

        Assert.Equal(KeyboardLock.PartitionWait, e.Display.Lock);
        Assert.Equal(Ibm3270LockReasons.PartitionWait, e.KeyboardLockReason);
        Assert.False(Ibm3270LockReasons.OnlyResetClears(e.KeyboardLockReason));
        Assert.True(e.DrawnStatusLine.Contains("X ←" + StatusLine3270.ClockSymbol + "→", StringComparison.Ordinal), e.DrawnStatusLine);
    }

    [Fact]
    public void ARefusedTriggerFieldIsReportedAsAnInvalidFieldOnlyResetClears()
    {
        // p. 4-24: a reply other than an affirmative one to a trigger field raises "the
        // invalid-field input-inhibit condition". Field at 0 is a trigger field (SFE with
        // validation X'C1' X'04', p. 4-21), typed into, then left with Tab, which sends it
        // (p. 4-23); the host answers with a Write without keyboard restore, a negative reply.
        var (e, errors) = Create();
        e.ProcessData(new byte[]
        {
            Command3270.EraseWrite, 0x02,
            Order3270.StartFieldExtended, 0x02, 0xC0, 0x40, 0xC1, FieldValidation.Trigger,
            Order3270.InsertCursor,
            Order3270.SetBufferAddress, 0x40, 0x45, Order3270.StartField, 0x40,
        });
        Assert.True(e.Display.Type('A'));
        e.Display.Tab();
        Assert.True(e.Display.TriggerPending);

        e.ProcessData(new byte[] { Command3270.Write, 0x00 });

        Assert.True(errors.Count == 0, string.Join("\n", errors));
        Assert.Equal(KeyboardLock.InvalidField, e.Display.Lock);
        Assert.Equal(Ibm3270LockReasons.InvalidField, e.KeyboardLockReason);
        Assert.True(Ibm3270LockReasons.OnlyResetClears(e.KeyboardLockReason));
    }

    [Fact]
    public void TheLockAfterAQueryReplyIsWaitingForTheHostNotAnOperatorError()
    {
        // After the query replies the display shows TWAIT until the host's next write (p. 3-20,
        // 10-5; RetroIO QueryReplySent). The host lifts it and Reset does not, so it must not be
        // reported as an operator error, which made WAITUNLOCK give up at once.
        var (e, _) = Create();
        e.ProcessData(new byte[] { Command3270.WriteStructuredField, 0x00, 0x05, 0x01, 0xFF, 0x02 });

        Assert.Equal(KeyboardLock.QueryReplySent, e.Display.Lock);
        Assert.Equal(Ibm3270LockReasons.WaitingForHost, e.KeyboardLockReason);
    }

    [Fact]
    public void ACharacterInALoadedSetIsAProgrammedSymbolCellWithTheDotsInTheirPlanes()
    {
        // Load PS, extended form, type 3 (row loading, p. 5-19), into RWS X'02' as LCID X'42',
        // code X'C1'. Two fields for the same slot: COLOR X'F2' (red) loads the red plane with
        // the top 8 rows lit, then COLOR X'F4' (green) loads the green plane with the bottom 8
        // rows lit; "the planes are ORed per dot" (p. 5-24) and each field leaves the other planes
        // alone (RetroIO's reading).
        var (e, errors) = Create();
        e.ProcessData(LoadPs(0x42, 0xC1, 0xF2, top: true));
        e.ProcessData(LoadPs(0x42, 0xC1, 0xF4, top: false));

        // Row 0 column 0: SA character set X'42' (type X'43', p. 4-19), then X'C1'.
        e.ProcessData(new byte[]
        {
            Command3270.EraseWrite, 0x02, Order3270.SetBufferAddress, 0x40, 0x40,
            Order3270.SetAttribute, 0x43, 0x42, 0xC1,
        });

        Assert.True(errors.Count == 0, string.Join("\n", errors));
        var cell = e.Buffer.GetCell(0, 0);
        Assert.Equal(DotSymbolStore.CharacterSet, cell.CharacterSet);
        Assert.Equal(DotSymbolStore.CodepointFor(0, 0xC1), cell.Codepoint);

        DotSymbolSet? set = e.DotSymbols!.Get(0);
        Assert.NotNull(set);
        Assert.True(set!.TriplePlane);
        Assert.Equal(9, set.Width);
        Assert.Equal(16, set.Height);
        Assert.Equal(2, set.GetDot(0xC1, 0, 0));    // red plane, bit 1
        Assert.Equal(2, set.GetDot(0xC1, 8, 7));
        Assert.Equal(4, set.GetDot(0xC1, 0, 8));    // green plane, bit 2
        Assert.Equal(4, set.GetDot(0xC1, 8, 15));

        // Mask 2 shows the colour X'F2', red; mask 4 X'F4', green (p. 4-18 values).
        Assert.Equal(Core.Terminal.Buffer.TerminalColor.FromRgb(0xFF, 0x00, 0x00), e.DotSymbols.PlaneColour(2));
        Assert.Equal(Core.Terminal.Buffer.TerminalColor.FromRgb(0x32, 0xCD, 0x32), e.DotSymbols.PlaneColour(4));
    }

    [Fact]
    public void TheBlankSlotAndAReleasedLocalIdAreDrawnBlank()
    {
        // "The X'40' slot is never loaded and always holds a blank" (p. 5-18). A Load PS that
        // gives the store another LCID releases X'42' (p. 5-22); a position that still carries
        // X'42' shows a blank here (the manual does not say what it shows - this terminal's choice).
        var (e, errors) = Create();
        e.ProcessData(LoadPs(0x42, 0xC1, 0xF2, top: true));
        e.ProcessData(new byte[]
        {
            Command3270.EraseWrite, 0x02, Order3270.SetBufferAddress, 0x40, 0x40,
            Order3270.SetAttribute, 0x43, 0x42, 0x40, 0xC1,
        });
        Assert.True(errors.Count == 0, string.Join("\n", errors));
        Assert.Equal(' ', (char)e.Buffer.GetCell(0, 0).Codepoint);
        Assert.Equal(DotSymbolStore.CharacterSet, e.Buffer.GetCell(0, 1).CharacterSet);

        e.ProcessData(LoadPs(0x43, 0xC1, 0xF2, top: true));
        e.Refresh();

        Assert.True(errors.Count == 0, string.Join("\n", errors));
        Assert.Equal(' ', (char)e.Buffer.GetCell(0, 1).Codepoint);
        Assert.NotEqual(DotSymbolStore.CharacterSet, e.Buffer.GetCell(0, 1).CharacterSet);
    }

    [Fact]
    public void AResetEmptiesTheRenderersCopyOfTheSymbols()
    {
        // Reset makes a new screen model (Ibm3270Emulator.Reset), whose sets are empty, so the
        // renderer's copy must not keep the dropped session's dots.
        var (e, _) = Create();
        e.ProcessData(LoadPs(0x42, 0xC1, 0xF2, top: true));
        Assert.NotNull(e.DotSymbols!.Get(0));

        e.Reset();

        Assert.Null(e.DotSymbols.Get(0));
    }

    private static (Ibm3270Emulator Emulator, List<string> Errors) Create()
    {
        var e = new Ibm3270Emulator(2);
        var errors = new List<string>();
        e.ProtocolError += errors.Add;
        return (e, errors);
    }

    // Create Partition (p. 5-11): PID, UOM/A-MODE 0 (cells, 12/14-bit), flags 0, H, W 80, RV,
    // CV 0, HV, WV 80, RW, CW 0, RS 1. 24 bytes from the length on.
    private static byte[] CreatePartition(byte pid, int h, int hv, int rv, int rw = 0) => new byte[]
    {
        Command3270.WriteStructuredField, 0x00, 0x18, 0x0C, pid, 0x00, 0x00,
        0x00, (byte)h, 0x00, 80, 0x00, (byte)rv, 0x00, 0x00, 0x00, (byte)hv, 0x00, 80,
        0x00, (byte)rw, 0x00, 0x00, 0x00, 0x01,
    };

    // A WSF with one Outbound 3270DS: X'40', PID, command, then the WCC and data (p. 5-40).
    private static byte[] Outbound(byte pid, byte command, params byte[] wccAndData)
    {
        int length = 5 + wccAndData.Length;
        var record = new byte[1 + length];
        record[0] = Command3270.WriteStructuredField;
        record[1] = (byte)(length >> 8);
        record[2] = (byte)length;
        record[3] = 0x40;
        record[4] = pid;
        record[5] = command;
        Array.Copy(wccAndData, 0, record, 6, wccAndData.Length);
        return record;
    }

    private static byte[] Address(int address)
    {
        var a = new byte[2];
        BufferAddress.Encode(address, 1920, a);
        return a;
    }

    // Load PS, extended form (p. 5-19 to 5-21): byte 3 X'83' = EXT and TYPE 3, LCID, CHAR, RWS
    // X'02', P LENGTH 6 (bytes 7 to 12), flags 0, LW 9, LH 16, SUBSN 0, COLOR. Then one type 3
    // shape: 16 rows of 9 bits each, joined without regard to bytes, the SHAPE padded to a whole
    // byte (p. 5-21: "each shape is padded to a whole byte"): 144 bits, 18 bytes. The top or
    // bottom 8 rows all lit.
    internal static byte[] LoadPs(byte lcid, byte code, byte colour, bool top)
    {
        var b = new List<byte> { 0x00, 0x00, 0x06, 0x83, lcid, code, 0x02, 0x06, 0x00, 0x09, 0x10, 0x00, colour };
        var shape = new byte[18];
        for (int row = 0; row < 16; row++)
        {
            bool lit = top ? row < 8 : row >= 8;
            for (int x = 0; x < 9 && lit; x++)
            {
                int bit = (row * 9) + x;
                shape[bit >> 3] |= (byte)(0x80 >> (bit & 7));
            }
        }

        b.AddRange(shape);
        b[0] = (byte)(b.Count >> 8);
        b[1] = (byte)b.Count;
        b.Insert(0, Command3270.WriteStructuredField);
        return b.ToArray();
    }
}
