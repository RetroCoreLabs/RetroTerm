//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Threading.Tasks;
using RetroTerm.Core.Protocols.TelnetServer.Telnet;
using RetroTerm.Core.Protocols.TelnetServer.Utilities;

namespace RetroTerm.TestServer.App;

/// <summary>
/// The texts SINTRAN III's VTM terminal tables send to a TDV terminal, byte for byte.
/// </summary>
/// <remarks>
/// <para><b>Where the bytes come from</b></para>
/// docs\spec\SINTRAN-TERMINAL-TYPES\terminal-types.json, file DDBTABLES-C11.VTM (the same bytes as
/// D11). <c>SintranTerminalTextsMatchTheJsonTests</c> reads the JSON and checks every string here
/// against it, so this table cannot drift from the decoded file.
///
/// <para><b>"Start" and "end" are a reading of the bytes, not a fact</b></para>
/// No manual describing the VTM table layout has been found. For types 53 to 103 the string just
/// AFTER the six-byte record <c>DA 01 00 6E 01 01</c> sets modes (it begins ESC Q and sets
/// <c>62;62</c>) and is taken as the start text, sent when a program takes the screen; the string
/// just BEFORE it resets them and is taken as the end text. For 110 and 113 the pair is items 26
/// and 27 (113: 26 and 28), far from the record, picked by their look. Type 3, the TDV 2115, has
/// no record at all: its six <c>SO letter SI</c> strings are replayed in file order and none is
/// claimed to be a start or an end text. See the README in the same folder.
/// </remarks>
internal static class SintranTerminalTexts
{
    /// <summary>
    /// Which RetroTerm emulator a SINTRAN type is replayed on.
    /// </summary>
    internal enum Model
    {
        /// <summary>
        /// TDV 2200 (types 53 to 103).
        /// </summary>
        Tdv2200,

        /// <summary>
        /// TDV 1200 (types 110 and 113).
        /// </summary>
        Tdv1200,

        /// <summary>
        /// TDV 2115 (type 3): replayed on a TDV 2200 put into 2115 compatible mode first.
        /// </summary>
        Tdv2115,
    }

    /// <summary>
    /// One SINTRAN terminal type and its texts.
    /// </summary>
    /// <param name="Type">
    /// The SINTRAN terminal type number.
    /// </param>
    /// <param name="Name">
    /// Its name in the type 999 list of the file.
    /// </param>
    /// <param name="Model">
    /// The emulator it is replayed on.
    /// </param>
    /// <param name="JsonItems">
    /// The item indexes in the JSON's <c>tail.items.list</c>, in the order the texts are sent.
    /// </param>
    /// <param name="Texts">
    /// The texts, as hex, in the same order: start text first, end text last (type 3: file order).
    /// </param>
    internal sealed record Entry(int Type, string Name, Model Model, int[] JsonItems, string[] Texts);

    /// <summary>
    /// Types 3, 53, 80, 83, 90, 93, 100, 103, 110 and 113.
    /// </summary>
    internal static readonly Entry[] Types =
    [
        new(3, "Tandberg TDV 2115", Model.Tdv2115, [1, 2, 3, 4, 5, 6],
            // <SO> <SI>, <SO>0<SI>, <SO>A<SI>, <SO>Q<SI>, <SO>a<SI>, <SO>q<SI>
            ["0E200F", "0E300F", "0E410F", "0E510F", "0E610F", "0E710F"]),

        new(53, "Tandberg TDV 2200/9 ND-NOTIS", Model.Tdv2200, [7, 5],
            // start <ESC>Q<ESC>[30;7;80l<ESC>[62;62h<SYN>, end <ESC>[66;62;80l<SYN>
            ["1B511B5B33303B373B38306C1B5B36323B36326816", "1B5B36363B36323B38306C16"]),

        new(80, "Tandberg TDV 2200/9 ND-NET", Model.Tdv2200, [7, 8, 5],
            // as 53, plus <DLE><x80><x80> (DLE cursor address row 0, column 0) after the start text
            ["1B511B5B33303B373B38306C1B5B36323B36326816", "108080", "1B5B36363B36323B38306C16"]),

        new(83, "Tandberg TDV 2200/9 V2 ND-NOTIS", Model.Tdv2200, [8, 6],
            // start ...<ESC>PL10<ESC>\ to <ESC>PL40<ESC>\, end the same four then <ESC>[66;62;80l
            ["1B511B5B33303B373B38306C1B5B36323B3632681B504C31301B5C1B504C32301B5C1B504C33301B5C1B504C34301B5C",
             "1B504C31301B5C1B504C32301B5C1B504C33301B5C1B504C34301B5C1B5B36363B36323B38306C"]),

        new(90, "Tandberg TDV 2200/9S ND-NET", Model.Tdv2200, [9, 6],
            // start as 83, end <ESC>[1;2;3;4R<ESC>[66;62;80l
            ["1B511B5B33303B373B38306C1B5B36323B3632681B504C31301B5C1B504C32301B5C1B504C33301B5C1B504C34301B5C",
             "1B5B313B323B333B34521B5B36363B36323B38306C"]),

        new(93, "Tandberg TDV 2200/9S ND-NOTIS", Model.Tdv2200, [9, 6],
            ["1B511B5B33303B373B38306C1B5B36323B3632681B504C31301B5C1B504C32301B5C1B504C33301B5C1B504C34301B5C",
             "1B5B313B323B333B34521B5B36363B36323B38306C"]),

        new(100, "Tandberg TDV 2200/9S 25 ND-NET", Model.Tdv2200, [9, 6],
            // start as 83 with <ESC>[><BS>h in the middle (BUGS.md B45), end as 90
            ["1B511B5B33303B373B38306C1B5B36323B3632681B5B3E08681B504C31301B5C1B504C32301B5C1B504C33301B5C1B504C34301B5C",
             "1B5B313B323B333B34521B5B36363B36323B38306C"]),

        new(103, "Tandberg TDV 2200/9S 25 ND-NOTIS", Model.Tdv2200, [9, 6],
            // start as 83 plus <ESC>[78l (mode 78, BUGS.md B44), end as 90
            ["1B511B5B33303B373B38306C1B5B36323B3632681B504C31301B5C1B504C32301B5C1B504C33301B5C1B504C34301B5C1B5B37386C",
             "1B5B313B323B333B34521B5B36363B36323B38306C"]),

        new(110, "Tandberg TDV 1200/1 ND-NET", Model.Tdv1200, [27, 26],
            // start <ESC>Q<ESC>[66h<ESC>[2w<ESC>[>8;9l<ESC>[0m<ESC>><ESC>[1Q, end <ESC>><ESC>[0m<ESC>[66l
            ["1B511B5B3636681B5B32771B5B3E383B396C1B5B306D1B3E1B5B3151", "1B3E1B5B306D1B5B36366C"]),

        new(113, "Tandberg TDV 1200/1 ND-NOTIS", Model.Tdv1200, [28, 26],
            // start as 110 with <ESC>> and <ESC>[0m swapped, end <ESC>[1w<ESC>><ESC>[0m<ESC>[66l
            ["1B511B5B3636681B5B32771B5B3E383B396C1B3E1B5B306D1B5B3151", "1B5B31771B3E1B5B306D1B5B36366C"]),
    ];

    /// <summary>
    /// What a host sends before type 3's strings, to put a TDV 2200 into 2115 compatible mode:
    /// CSI 66 l (TDV 2215 Functional Specifications 3.1 and 8.7.1; ND-12054-1 8.1).
    /// </summary>
    /// <remarks>
    /// Not part of the SINTRAN table. RetroTerm has no TDV 2115 emulator of its own; the TDV
    /// models in 2115 mode stand in for one.
    /// </remarks>
    internal static readonly byte[] Enter2115Mode = [0x1B, 0x5B, 0x36, 0x36, 0x6C];

    /// <summary>
    /// The bytes of one text.
    /// </summary>
    /// <param name="hex">
    /// The text as hex, two digits a byte.
    /// </param>
    /// <returns>
    /// The bytes.
    /// </returns>
    internal static byte[] Bytes(string hex) => Convert.FromHexString(hex);
}

public partial class TestServerApp
{
    /// <summary>
    /// Sends every SINTRAN start and end text in <see cref="SintranTerminalTexts.Types"/> that fits
    /// the detected TDV model, each one labelled, so a person can watch what the terminal does.
    /// </summary>
    /// <param name="session">
    /// The telnet session.
    /// </param>
    private async Task RunSintranTerminalTextsAsync(TelnetSession session)
    {
        SintranTerminalTexts.Model wanted = StateOf(session).DetectedTerminalType == TerminalType.TDV1200
            ? SintranTerminalTexts.Model.Tdv1200
            : SintranTerminalTexts.Model.Tdv2200;

        await session.WriteAsync("\r\n\x1b[1;36m=== SINTRAN VTM start and end texts ===\x1b[0m\r\n");
        await session.WriteAsync("Bytes from DDBTABLES-C11.VTM. Which is start and which is end is inferred.\r\n");

        SintranTerminalTexts.Entry[] types = SintranTerminalTexts.Types;
        for (int i = 0; i < types.Length; i++)
        {
            SintranTerminalTexts.Entry entry = types[i];
            if (entry.Model != wanted)
            {
                continue;
            }

            await session.WriteAsync($"\r\nType {entry.Type}, {entry.Name}\r\n");
            for (int t = 0; t < entry.Texts.Length; t++)
            {
                await session.WriteAsync($"  text {t + 1} of {entry.Texts.Length}: {entry.Texts[t]}\r\n");
                await session.WriteBytesAsync(SintranTerminalTexts.Bytes(entry.Texts[t]));
            }
        }

        await session.WriteAsync("\r\nDone. Unhandled sequences show in the terminal's own list.\r\n");
    }
}
