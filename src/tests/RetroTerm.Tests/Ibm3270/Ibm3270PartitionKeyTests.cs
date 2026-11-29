//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//


using RetroIO.Protocols.Tn3270;

using RetroTerm.Core.Terminal.Input;
using RetroTerm.Ibm3270;

using Xunit;

namespace RetroTerm.Tests.Ibm3270
{
    /// <summary>
    /// The partition keys on a 3270 tab (Ronny's choice, 29 November 2026): Ctrl+Shift+Right is
    /// the Jump key (GA23-0059-4 p. 2-5), Ctrl+Shift+PgUp shows the rows above in the active
    /// partition (IBM's Scroll Down, p. 7-17) and Ctrl+Shift+PgDn the rows below (Scroll Up,
    /// p. 7-16). The same keys by name through PressNamedKey, which SENDKEY and MCP use.
    /// </summary>
    public class Ibm3270PartitionKeyTests
    {
        [Fact]
        public void CtrlShiftRightJumpsToTheNextPartition()
        {
            var emulator = new Ibm3270Emulator(2);
            emulator.ProcessData(CreatePartition(1, rows: 5, viewportRow: 0, viewportRows: 5));
            emulator.ProcessData(CreatePartition(2, rows: 5, viewportRow: 10, viewportRows: 5));
            byte first = emulator.Display.ActivePartitionId;

            Assert.True(emulator.HandleKey("Right", shift: true, control: true, alt: false));
            Assert.NotEqual(first, emulator.Display.ActivePartitionId);

            // And back again: after the highest PID comes the lowest (p. 2-5).
            Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey("JUMP", out _));
            Assert.Equal(first, emulator.Display.ActivePartitionId);
        }

        [Fact]
        public void CtrlShiftPageDownAndPageUpScrollTheActivePartition()
        {
            // 10 rows of presentation space in a 5-row viewport, RS 1 (p. 5-11, 7-16).
            var emulator = new Ibm3270Emulator(2);
            emulator.ProcessData(CreatePartition(1, rows: 10, viewportRow: 0, viewportRows: 5));
            Partition3270 partition = emulator.Display.ActivePartition;
            Assert.True(partition.Scrolls);
            Assert.Equal(0, partition.WindowRow);

            // PgDn shows the rows below: the window moves down the presentation space.
            Assert.True(emulator.HandleKey("PageDown", shift: true, control: true, alt: false));
            Assert.Equal(1, emulator.Display.ActivePartition.WindowRow);

            // PgUp shows the rows above again.
            Assert.True(emulator.HandleKey("PageUp", shift: true, control: true, alt: false));
            Assert.Equal(0, emulator.Display.ActivePartition.WindowRow);

            // By name, as SENDKEY IBM.SCROLLUP / IBM.SCROLLDOWN.
            Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey("SCROLLUP", out _));
            Assert.Equal(1, emulator.Display.ActivePartition.WindowRow);
            Assert.Equal(NamedKeyResult.Pressed, emulator.PressNamedKey("SCROLLDOWN", out _));
            Assert.Equal(0, emulator.Display.ActivePartition.WindowRow);
        }

        [Fact]
        public void OtherCtrlShiftKeysStayWithRetroTerm()
        {
            // Copy, paste, find, select all and previous tab are RetroTerm's own.
            var emulator = new Ibm3270Emulator(2);
            Assert.False(emulator.HandleKey("C", shift: true, control: true, alt: false));
            Assert.False(emulator.HandleKey("V", shift: true, control: true, alt: false));
            Assert.False(emulator.HandleKey("Tab", shift: true, control: true, alt: false));
            Assert.False(emulator.HandleKey("Left", shift: true, control: true, alt: false));
        }

        // Create Partition (GA23-0059-4 p. 5-11): PID, UOM 0, flags 0, H rows by 80, at viewport
        // row RV column 0, HV rows by 80, window at 0,0, RS 1.
        private static byte[] CreatePartition(byte pid, int rows, int viewportRow, int viewportRows) => new byte[]
        {
            Command3270.WriteStructuredField, 0x00, 0x18, 0x0C, pid, 0x00, 0x00,
            0x00, (byte)rows, 0x00, 80, 0x00, (byte)viewportRow, 0x00, 0x00, 0x00, (byte)viewportRows, 0x00, 80,
            0x00, 0x00, 0x00, 0x00, 0x00, 0x01,
        };
    }
}
