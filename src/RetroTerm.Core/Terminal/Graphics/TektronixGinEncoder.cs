//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Graphics;

/// <summary>
/// Encodes a crosshair position into the bytes a Tektronix 4014 sends back to the host.
///
/// This is the GIN half of the graphics foundation: the reverse of the keyboard path, same shape.
/// A pointer moves, the active graphics module turns it into report bytes, and those go out on the
/// same single host-reply channel everything else uses.
///
/// The layout is verified against <c>spec\Tektronix\nd-graphic-terminal-analysis.md</c>, which
/// carries both the bit tags and a worked example from a disassembled ND test program — the example
/// is reproduced exactly by <c>TektronixGinEncoderTests.TheWorkedExampleFromTheSpecEncodesByteForByte</c>,
/// so this is pinned to a primary source rather than to a reading of it.
///
/// A ten-bit coordinate is split into two five-bit halves, each carrying tag bits that tell the host
/// which half of which axis it is looking at:
/// <code>
///   Hi byte: 0 0 1 D9 D8 D7 D6 D5     tag 001
///   Lo byte: T1 T0 1 D4 D3 D2 D1 D0   tag varies by axis
///
///   Hi Y: 0x20 or-ed with the top five bits of y
///   Lo Y: 0x60 or-ed with the low five bits of y
///   Hi X: 0x20 or-ed with the top five bits of x
///   Lo X: 0x40 or-ed with the low five bits of x
/// </code>
///
/// Every method writes into a caller's span and returns how many bytes it wrote. Nothing here
/// allocates: a crosshair being dragged emits one of these per pointer move.
/// </summary>
public static class TektronixGinEncoder
{
    /// <summary>
    /// Bytes a real Tektronix 4014 sends: a lead byte and four coordinate bytes.
    /// </summary>
    public const int StandardReportLength = 5;

    /// <summary>
    /// Bytes a Norsk Data graphic terminal sends: the standard five plus two of its own.
    /// </summary>
    public const int NorskDataReportLength = 7;

    /// <summary>
    /// Encodes a standard Tektronix 4014 report.
    /// </summary>
    /// <param name="destination">
    /// At least <see cref="StandardReportLength"/> bytes.
    /// </param>
    /// <param name="lead">
    /// The first byte. Two things arrive here depending on what prompted the report: the ASCII code
    /// of the key the user pressed while the crosshair was up, or the terminal STATUS byte when the
    /// host asked with <c>ESC ENQ</c>. Same five-byte shape either way, which is why the caller
    /// picks it rather than this method.
    /// </param>
    /// <param name="logicalX">
    /// Crosshair X in the terminal's own space, 0..1023.
    /// </param>
    /// <param name="logicalY">
    /// Crosshair Y in the terminal's own space, 0..1023.
    /// </param>
    /// <returns>
    /// Bytes written.
    /// </returns>
    public static int Encode(Span<byte> destination, byte lead, int logicalX, int logicalY)
    {
        if (destination.Length < StandardReportLength)
        {
            throw new ArgumentException(
                $"A GIN report needs {StandardReportLength} bytes.", nameof(destination));
        }

        // Ten bits per axis is all the encoding has room for. A coordinate outside that would
        // silently wrap into a different position on screen, so it is clamped where the damage is
        // visible rather than masked where it is not.
        int x = Clamp10Bit(logicalX);
        int y = Clamp10Bit(logicalY);

        // The 4010 GIN report: "4010-xy-report = HiX-report LoX-report HiY-report LoY-report", and
        // "These are all seven-bit ASCII characters with high-order bits "01"" (070-5141-01 page
        // 7-335). X FIRST, every byte 20h-3Fh. Until 10 December 2026 this sent HiY LoY HiX LoX with
        // the vector tags 60h and 40h; vttest decoded a cross-hair at the top-left as (779, 0), the
        // opposite corner, because it reads x from bytes 1-2 and y from bytes 3-4 (vttest
        // tek4014.c, tek_coord). The TDV 2200 board's light-pen report is X first too. BUGS.md B73.
        destination[0] = lead;
        destination[1] = (byte)(0x20 | ((x >> 5) & 0x1F));   // Hi X
        destination[2] = (byte)(0x20 | (x & 0x1F));          // Lo X
        destination[3] = (byte)(0x20 | ((y >> 5) & 0x1F));   // Hi Y
        destination[4] = (byte)(0x20 | (y & 0x1F));          // Lo Y

        return StandardReportLength;
    }

    /// <summary>
    /// Encodes the Norsk Data form: the standard five bytes plus two that say which ND this is.
    ///
    /// THIS IS HOW A HOST TELLS AN ND FROM A REAL 4014. Both answer the same standard
    /// <c>ESC ENQ</c>; the ND simply answers with two more bytes, each masked to seven bits, and
    /// those two identify the model — ND-324/Notis, ND-325/Net, ND-246, ND-285, ND-320, ND-322.
    /// A host that reads five bytes and stops is talking to a Tektronix; one that gets seven knows
    /// it has an ND and which one.
    /// </summary>
    /// <remarks>
    /// <para><b>A conflict in the spec, recorded rather than papered over (10 August 2026)</b></para>
    /// The GIN section of <c>spec\Tektronix\nd-graphic-terminal-analysis.md</c> describes bytes 5
    /// and 6 of an <c>ESC ENQ</c> reply as "CR (optional), EOT (optional)". Its detection section,
    /// quoting the disassembled parsing code at <c>ram:c751-c775</c>, reads them as the two ND
    /// extension bytes, and its own worked example ends <c>40 40</c>, which is neither CR
    /// (<c>0x0D</c>) nor EOT (<c>0x04</c>). The parsing code and the example agree, and the
    /// detection validator requires at least 7 bytes, so the extension-byte reading is what this
    /// method implements. The "CR/EOT optional" line looks like generic Tek 4014 prose that
    /// survived a copy.
    ///
    /// This seven-byte reading has NOT been confirmed against hardware.
    /// </remarks>
    /// <param name="destination">
    /// At least <see cref="NorskDataReportLength"/> bytes.
    /// </param>
    /// <param name="lead">
    /// The first byte: the key the user pressed, or the terminal status byte when the host asked
    /// with <c>ESC ENQ</c>.
    /// </param>
    /// <param name="logicalX">
    /// Crosshair X in the terminal's own space.
    /// </param>
    /// <param name="logicalY">
    /// Crosshair Y in the terminal's own space.
    /// </param>
    /// <param name="modelByte1">
    /// First model byte; masked to seven bits, as the terminal does.
    /// </param>
    /// <param name="modelByte2">
    /// Second model byte; masked to seven bits.
    /// </param>
    /// <returns>
    /// Bytes written.
    /// </returns>
    public static int EncodeNorskData(Span<byte> destination, byte lead, int logicalX, int logicalY,
        byte modelByte1, byte modelByte2)
    {
        if (destination.Length < NorskDataReportLength)
        {
            throw new ArgumentException(
                $"An ND GIN report needs {NorskDataReportLength} bytes.", nameof(destination));
        }

        // The ND form keeps the layout nd-graphic-terminal-analysis.md gives for the ND graphic
        // terminal: HiY LoY HiX LoX with the vector tags. It is NOT the 4010 report the standard
        // Encode now sends, and it is NOT verified (the analysis's example was written, not
        // recorded, and the Y-first reading of the ND test program is another session's). BUGS.md B73.
        int x = Clamp10Bit(logicalX);
        int y = Clamp10Bit(logicalY);
        destination[0] = lead;
        destination[1] = (byte)(0x20 | ((y >> 5) & 0x1F));   // Hi Y
        destination[2] = (byte)(0x60 | (y & 0x1F));          // Lo Y
        destination[3] = (byte)(0x20 | ((x >> 5) & 0x1F));   // Hi X
        destination[4] = (byte)(0x40 | (x & 0x1F));          // Lo X

        // The receiving end ANDs each with 0x7F, so anything in the top bit is lost in transit.
        // Masking here means what we send is what a host will read back.
        destination[5] = (byte)(modelByte1 & 0x7F);
        destination[6] = (byte)(modelByte2 & 0x7F);

        return NorskDataReportLength;
    }

    /// <summary>
    /// Reads a coordinate back out of an encoded report — the host's side of the same wire.
    ///
    /// Here so the encoding is stated once. A test that decoded with its own copy of the bit
    /// arithmetic would agree with a wrong encoder just as happily as with a right one.
    /// </summary>
    /// <param name="report">
    /// A standard 4010 GIN report, as Encode writes it: lead, HiX, LoX, HiY, LoY.
    /// </param>
    /// <param name="logicalX">
    /// The X read back.
    /// </param>
    /// <param name="logicalY">
    /// The Y read back.
    /// </param>
    /// <returns>
    /// False if the report is too short or a position byte is outside 20h-3Fh.
    /// </returns>
    public static bool TryDecode(ReadOnlySpan<byte> report, out int logicalX, out int logicalY)
    {
        logicalX = 0;
        logicalY = 0;

        if (report.Length < StandardReportLength) return false;

        // All four position bytes carry high-order bits 01 (070-5141-01 page 7-335).
        for (int i = 1; i < StandardReportLength; i++)
        {
            if ((report[i] & 0xE0) != 0x20) return false;
        }

        logicalX = ((report[1] & 0x1F) << 5) | (report[2] & 0x1F);
        logicalY = ((report[3] & 0x1F) << 5) | (report[4] & 0x1F);
        return true;
    }

    /// <summary>
    /// Reads a coordinate back out of a Norsk Data report, as EncodeNorskData writes it: lead,
    /// HiY, LoY (tag 60h), HiX, LoX (tag 40h). NOT verified against hardware; BUGS.md B73.
    /// </summary>
    /// <param name="report">
    /// The report.
    /// </param>
    /// <param name="logicalX">
    /// The X read back.
    /// </param>
    /// <param name="logicalY">
    /// The Y read back.
    /// </param>
    /// <returns>
    /// False if the report is too short or its tag bits are not the ND ones.
    /// </returns>
    public static bool TryDecodeNorskData(ReadOnlySpan<byte> report, out int logicalX, out int logicalY)
    {
        logicalX = 0;
        logicalY = 0;

        if (report.Length < StandardReportLength) return false;

        if ((report[1] & 0xE0) != 0x20) return false;   // Hi Y
        if ((report[2] & 0xE0) != 0x60) return false;   // Lo Y
        if ((report[3] & 0xE0) != 0x20) return false;   // Hi X
        if ((report[4] & 0xE0) != 0x40) return false;   // Lo X

        logicalY = ((report[1] & 0x1F) << 5) | (report[2] & 0x1F);
        logicalX = ((report[3] & 0x1F) << 5) | (report[4] & 0x1F);
        return true;
    }

    private static int Clamp10Bit(int value)
    {
        if (value < 0) return 0;
        if (value > 1023) return 1023;
        return value;
    }
}
