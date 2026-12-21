//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

namespace RetroTerm.Core.Terminal.Emulators.TDV
{
    /// <summary>
    /// What the TDV 2215 does with one keyboard code, as far as the host and the session see it.
    /// </summary>
    public enum Tdv2215KeyOutcome
    {
        /// <summary>
        /// Bytes go to the host (they are in the output list).
        /// </summary>
        Sent,

        /// <summary>
        /// Nothing goes to the host: the code is ignored, or does a local thing that sends nothing.
        /// </summary>
        Nothing,

        /// <summary>
        /// CLEAR (FBh): local, nothing sent. The session ends a privacy message with it.
        /// </summary>
        Clear,

        /// <summary>
        /// BREAK (F9h): no byte is sent; the session gives the connection a break.
        /// </summary>
        Break,

        /// <summary>
        /// What the firmware does here has not been read. Nothing is sent and the reason is given,
        /// so the gap shows instead of a made-up answer (BUGS.md B53).
        /// </summary>
        NotKnown,
    }

    /// <summary>
    /// What one key press on a TDV 2215 did.
    /// </summary>
    public sealed class Tdv2215KeyPress
    {
        /// <summary>
        /// Makes the answer for one press.
        /// </summary>
        /// <param name="outcome">
        /// What happened.
        /// </param>
        /// <param name="bytes">
        /// The bytes for the host (empty unless the outcome is Sent).
        /// </param>
        /// <param name="reason">
        /// Why nothing could be done, for NotKnown; otherwise null.
        /// </param>
        public Tdv2215KeyPress(Tdv2215KeyOutcome outcome, byte[] bytes, string? reason)
        {
            Outcome = outcome;
            Bytes = bytes;
            Reason = reason;
        }

        /// <summary>
        /// What happened.
        /// </summary>
        public Tdv2215KeyOutcome Outcome { get; }

        /// <summary>
        /// The bytes sent to the host (empty unless the outcome is Sent).
        /// </summary>
        public byte[] Bytes { get; }

        /// <summary>
        /// Why nothing could be done, for NotKnown; otherwise null.
        /// </summary>
        public string? Reason { get; }
    }

    /// <summary>
    /// The TDV 2215 firmware's handling of a keyboard code: which bytes go to the host.
    /// </summary>
    /// <remarks>
    /// <para><b>Where every row comes from</b></para>
    /// docs/spec/TDV1200/ROM/ghidra-command-lists.md, section "Keyboard codes: what each one does
    /// (TDV 2215, read 20 December 2026)": the routine key_code_dispatch at 21BA in the 2215's 8085
    /// code. Each case below names the address the section gives for it. Rows the section marks NOT
    /// KNOWN answer <see cref="Tdv2215KeyOutcome.NotKnown"/> and send nothing.
    ///
    /// <para><b>Why a class of its own</b></para>
    /// The TDV 2200 types through TDV2200KeyRegistry, which is measured against the 2200's own
    /// firmware and is not touched. The 2215 has no 128-word key table like the 2200/9 S: its
    /// firmware splits the codes by range into compare chains and two jump tables, and the code
    /// comes from its own keyboard, the 4024 (<see cref="Tdv4024Keyboard"/>).
    /// No key surface reaches this table since 21 December 2026: the 4024 had no photo or manual
    /// behind it, photos of a TDV 2215 keyboard (the Tandberg hardware folder) show the 4580 shape,
    /// and a 2215 types through TDV2200KeyRegistry again (Ronny; BUGS.md B53).
    ///
    /// <para><b>State that is not here</b></para>
    /// MODE's second press, BREAK eating the next key, and the privacy message's wait for CLEAR
    /// depend on what came before; <see cref="TDV2215Emulator.PressKeyboardCode"/> keeps that.
    /// This class is only the table.
    /// </remarks>
    public static class Tdv2215KeyCodes
    {
        /// <summary>
        /// MODE (F8h, 2494).
        /// </summary>
        public const int ModeCode = 0xF8;

        /// <summary>
        /// BREAK (F9h, 24BA).
        /// </summary>
        public const int BreakCode = 0xF9;

        /// <summary>
        /// LINE (FAh, 24C9).
        /// </summary>
        public const int LineCode = 0xFA;

        /// <summary>
        /// Works out what the firmware does with one keyboard code.
        /// </summary>
        /// <param name="code">
        /// The keyboard code, 00h to FFh.
        /// </param>
        /// <param name="extendedControl">
        /// True when Extended Control Mode is on (RAM 5F22 not 0; RetroTerm's mode 66, the opposite
        /// of 2115 compatibility). The keys marked "Ext" in the section send nothing without it.
        /// </param>
        /// <param name="pushKeys">
        /// The push keys' stored text, for codes A0h to AFh.
        /// </param>
        /// <param name="output">
        /// The bytes for the host are added here.
        /// </param>
        /// <param name="reason">
        /// For <see cref="Tdv2215KeyOutcome.NotKnown"/>: why, in words. Otherwise null.
        /// </param>
        /// <returns>
        /// What happens.
        /// </returns>
        public static Tdv2215KeyOutcome Translate(int code, bool extendedControl, TDVPushKeys pushKeys,
            List<byte> output, out string? reason)
        {
            reason = null;

            // A push key's text goes through 21BA byte by byte as if typed (2127).
            if (code >= 0xA0 && code <= 0xAF)
            {
                return SendPushKey(code, extendedControl, pushKeys, output, out reason);
            }

            return TranslateOne(code, extendedControl, output, out reason);
        }

        // Every code but a push key. Kept apart so a push key's text cannot start another push key
        // here: what the firmware does then is not read (the text buffer 581C is refilled while it
        // is being read), so SendPushKey refuses it.
        private static Tdv2215KeyOutcome TranslateOne(int code, bool extendedControl, List<byte> output, out string? reason)
        {
            reason = null;

            // 00h-7Fh: 21BC -> 2531, the byte is sent as it is.
            if (code >= 0x00 && code <= 0x7F) return Send(output, (byte)code);

            switch (code)
            {
                // 99h: 2351 -> 252F, HT. 9Ah: 234C -> 252F, LF.
                case 0x99: return Send(output, 0x09);
                case 0x9A: return Send(output, 0x0A);

                // 92h, 94h, 95h, 98h (2356-2367), 9Eh, 9Fh (236F): ignored.
                case 0x92:
                case 0x94:
                case 0x95:
                case 0x98:
                case 0x9E:
                case 0x9F:
                    return Tdv2215KeyOutcome.Nothing;

                // B0h-BFh, the table key_b0_bf_table 238B.
                case 0xB0: return SendCsi(output, extendedControl, (byte)'@');  // 2547
                case 0xB1: return Send(output, 0x1C);                           // 23AB FS
                case 0xB2: return Send(output, 0x0B);                           // 23B0 VT
                case 0xB3: return Send(output, 0x18);                           // 23B5 CAN
                case 0xB4: return Send(output, 0x08);                           // 23BA BS
                case 0xB8: return Send(output, 0x1D);                           // 23BF GS
                case 0xBC: return SendCsi(output, extendedControl, (byte)'L');  // 2547
                case 0xBD: return SendCsi(output, extendedControl, (byte)'M');  // 2547
                case 0xBE: return Send(output, (byte)'0', (byte)'0');           // 23C9
                case 0xBF: return Send(output, (byte)'0', (byte)'0', (byte)'0'); // 23C4

                // C0h-DFh, the compare chain at 23D1.
                case 0xC0: return SendCsi(output, extendedControl, (byte)'P');  // 23D1 -> 2547
                case 0xC3: return Send(output, 0x0C);                           // 2411 FF
                case 0xC4: return Send(output, 0x17);                           // 2416 ETB
                case 0xC5: return SendCsi(output, extendedControl, (byte)'U');  // 23E0 -> 2547
                case 0xC6: return SendCsi(output, extendedControl, (byte)'V');  // 23E5 -> 2547
                case 0xCA: return SendCsi(output, extendedControl, (byte)'Z');  // 23EA -> 2547, TAB left
                case 0xCD: return Send(output, 0x0D);                           // 23EF -> 252F CR
                case 0xCE: return Send(output, 0x0E);                           // SO
                case 0xCF: return Send(output, 0x0F);                           // SI
                case 0xD7: return SendCsi(output, extendedControl, (byte)'g');  // 2403 -> 2547
                case 0xDB: return Send(output, 0x1B);                           // 23FE -> 240B, ESC alone, Extended Control not tested

                // E0h-FFh, the table key_e0_ff_table 2421.
                case 0xEA: return Send(output, (byte)'-');                      // 2468
                case 0xEB: return Send(output, (byte)'.');                      // 246D
                case 0xEC: return Send(output, (byte)' ');                      // 2472
                case 0xED: return Send(output, 0x0D);                           // 2477 CR
                case 0xEE: return Send(output, 0x08);                           // 23BA BS
                case 0xF0: return Send(output, 0x19);                           // 2481 EM, ERPAGE
                case 0xF1: return Send(output, 0x04);                           // 247C EOT, ERLINE
                case 0xF2: return SendCsi(output, extendedControl, (byte)'N');  // 2486

                // F8h MODE (2494): local, nothing sent on the first press. The second press is the
                // caller's business (TDV2215Emulator.PressKeyboardCode).
                case ModeCode: return Tdv2215KeyOutcome.Nothing;

                // F9h BREAK (24BA): local, no byte sent.
                case BreakCode: return Tdv2215KeyOutcome.Break;

                // FAh LINE (24C9): calls 3FB8, which goes on to 3FE2, not read.
                case LineCode:
                    reason = "LINE (keyboard code FAh) calls 3FB8 and 3FE2 in the 2215 firmware, which are not read";
                    return Tdv2215KeyOutcome.NotKnown;

                // FBh CLEAR (24CF): local, nothing sent.
                case Tdv4024Keyboard.ClearCode: return Tdv2215KeyOutcome.Clear;

                // FCh, FDh PRINT (24F8, 2517): depend on Printer Mode (5F28). This table alone does
                // not know the mode, so it says not known; TDV2215Emulator.
                // PressKeyboardCode handles these two by its PrinterMode before it gets here.
                case 0xFC:
                case 0xFD:
                    reason = "PRINT (keyboard code " + code.ToString("X2")
                        + "h) depends on the Printer Mode set-up (Local, Remote, Log), which this table is not given; TDV2215Emulator decides it";
                    return Tdv2215KeyOutcome.NotKnown;
            }

            // 80h-91h, 93h, 96h, 97h, 9Bh-9Dh: 236C -> 2537, Ext: ESC then code - 40h.
            if ((code >= 0x80 && code <= 0x91) || code == 0x93 || code == 0x96 || code == 0x97
                || (code >= 0x9B && code <= 0x9D))
            {
                if (!extendedControl) return Tdv2215KeyOutcome.Nothing;
                return Send(output, 0x1B, (byte)(code - 0x40));
            }

            // E0h-E9h: 2461, the digit code AND 0Fh OR 30h.
            if (code >= 0xE0 && code <= 0xE9) return Send(output, (byte)((code & 0x0F) | 0x30));

            // Everything left in 80h-FFh is one of the ignored rows: B5h-B7h, B9h-BBh (238B);
            // C1h, C2h, C7h-C9h, CBh, CCh, D0h-D6h, D8h-DAh, DCh-DFh (2408); EFh, F3h-F7h, FEh,
            // FFh (the 2421 table). 41 in all, with the six in 92h-9Fh above.
            if (code >= 0x80 && code <= 0xFF) return Tdv2215KeyOutcome.Nothing;

            reason = "keyboard code " + code + " is outside 00h-FFh";
            return Tdv2215KeyOutcome.NotKnown;
        }

        // A0h-AFh, 237D: push key 01-16 (code AND 0Fh = key 0-15). 0169 (1E72) copies the key's text
        // from the set-up store to RAM 581C, ends it with 00 and cuts trailing spaces; then each byte
        // goes through 21BA as if typed: bytes below 80h are sent, 80h and up act as key codes.
        private static Tdv2215KeyOutcome SendPushKey(int code, bool extendedControl, TDVPushKeys pushKeys,
            List<byte> output, out string? reason)
        {
            reason = null;

            // RetroTerm's push key store numbers its keys from 1; key 0 in the firmware's count is
            // push key 01 in the section's words.
            string text = pushKeys.GetKeySequence((code & 0x0F) + 1);

            // The text ends at its 00 (the reader at 2127 stops there), and trailing spaces are cut.
            int end = text.IndexOf('\0');
            if (end < 0) end = text.Length;
            while (end > 0 && text[end - 1] == ' ') end--;

            // Work into a list of its own, so a byte the firmware's handling of is not known leaves
            // nothing half-sent.
            var bytes = new List<byte>(end);
            for (int i = 0; i < end; i++)
            {
                int b = text[i];
                if (b > 0xFF)
                {
                    reason = "push key text holds a character above FFh, which is not a byte";
                    return Tdv2215KeyOutcome.NotKnown;
                }

                if (b >= 0xA0 && b <= 0xAF)
                {
                    reason = "push key text holds another push key code (" + b.ToString("X2")
                        + "h); what the firmware does when 581C is refilled while it is read is not read";
                    return Tdv2215KeyOutcome.NotKnown;
                }

                Tdv2215KeyOutcome one = TranslateOne(b, extendedControl, bytes, out string? why);
                if (one == Tdv2215KeyOutcome.Sent || one == Tdv2215KeyOutcome.Nothing) continue;

                // A local key (MODE, BREAK, LINE, CLEAR, PRINT) inside a push key's text: the
                // interplay with the text still waiting at 5808 is not read.
                reason = why ?? ("push key text holds keyboard code " + b.ToString("X2")
                    + "h, a local key; what it does in the middle of a push key's text is not read");
                return Tdv2215KeyOutcome.NotKnown;
            }

            if (bytes.Count == 0) return Tdv2215KeyOutcome.Nothing;
            for (int i = 0; i < bytes.Count; i++) output.Add(bytes[i]);
            return Tdv2215KeyOutcome.Sent;
        }

        private static Tdv2215KeyOutcome Send(List<byte> output, byte a)
        {
            output.Add(a);
            return Tdv2215KeyOutcome.Sent;
        }

        private static Tdv2215KeyOutcome Send(List<byte> output, byte a, byte b)
        {
            output.Add(a);
            output.Add(b);
            return Tdv2215KeyOutcome.Sent;
        }

        private static Tdv2215KeyOutcome Send(List<byte> output, byte a, byte b, byte c)
        {
            output.Add(a);
            output.Add(b);
            output.Add(c);
            return Tdv2215KeyOutcome.Sent;
        }

        // 2547 -> 2589: CSI is sent as the two bytes 1B 5B, and only with Extended Control on (2592).
        private static Tdv2215KeyOutcome SendCsi(List<byte> output, bool extendedControl, byte final)
        {
            if (!extendedControl) return Tdv2215KeyOutcome.Nothing;
            return Send(output, 0x1B, 0x5B, final);
        }
    }
}
