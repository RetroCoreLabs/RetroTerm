//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Emulators.TDV
{
    /// <summary>
    /// What the TDV 2215's keyboard, the 4024, remembers between key presses: whether LOCK is
    /// latched and whether CAPS is on.
    /// </summary>
    /// <remarks>
    /// <para><b>Where it comes from</b></para>
    /// The keyboard ROM's own code, 961292 2.asm, routine CheckSpecialKeys and the routines it
    /// calls. The ROM keeps these as bits of its register r4:
    ///  - DoLOCK (lines 452-457) sets the Lock bit and the Lock lamp. Nothing clears it but
    ///    DoSHIFT (lines 445-448), which turns the Lock lamp off and clears the bit, so LOCK
    ///    latches like a held Shift until Shift is pressed. When no special key is held (line 403,
    ///    AND ECh) only Ctrl, Shift and the Caps-held bit are cleared; Lock and Caps stay.
    ///  - DoCAPS (lines 469-482) turns CAPS on when it is off and off when it is on, once per press
    ///    (the Caps-held bit stops it toggling again while the key stays down), with the Caps lamp.
    /// Neither LOCK nor CAPS sends anything to the terminal.
    ///
    /// <para><b>Who keeps it</b></para>
    /// <see cref="TDV2215Emulator"/> holds one, as the keyboard is part of the terminal; the
    /// session's key path (TerminalSession.PressTdv2215KeyAsync) reads and changes it on the
    /// session thread only. The lamps are not shown anywhere yet (BUGS.md B53).
    /// </remarks>
    public sealed class Tdv4024KeyboardState
    {
        /// <summary>
        /// True while LOCK is latched (r4 bit 2): keys go the Shift way until Shift is pressed.
        /// </summary>
        public bool LockOn { get; private set; }

        /// <summary>
        /// True while CAPS is on (r4 bit 3).
        /// </summary>
        public bool CapsOn { get; private set; }

        /// <summary>
        /// Presses one of the special keys (SHIFT, LOCK, CTRL, CAPS) on its own.
        /// </summary>
        /// <param name="position">
        /// The key position: B99 or B11 (SHIFT), C0 (LOCK), D0 (CTRL), E0 (CAPS).
        /// </param>
        /// <returns>
        /// True when the position is a special key (the press is used up here and sends nothing);
        /// false for any other key.
        /// </returns>
        public bool PressSpecialKey(string position)
        {
            switch (position)
            {
                case "B99":
                case "B11":
                    // DoSHIFT: "turn off lock".
                    LockOn = false;
                    return true;

                case "C0":
                    // DoLOCK: sets the bit; pressing LOCK again keeps it set.
                    LockOn = true;
                    return true;

                case "E0":
                    // DoCAPS: one toggle per press.
                    CapsOn = !CapsOn;
                    return true;

                case "D0":
                    // DoCTRL: only the held-Ctrl bit, which goes when the key is let go.
                    return true;

                default:
                    return false;
            }
        }

        /// <summary>
        /// A key is pressed with Shift held: the ROM has run DoSHIFT while Shift was down, so LOCK
        /// is let go.
        /// </summary>
        /// <param name="ctrl">
        /// True when Ctrl is held as well.
        /// </param>
        /// <remarks>
        /// CheckSpecialKeys handles one special key per scan, CTRL before SHIFT (lines 395-398), so
        /// with Ctrl held DoSHIFT runs only if Shift went down first. Which came first is not known
        /// to RetroTerm, so with Ctrl held the Lock is left as it is (BUGS.md B53).
        /// </remarks>
        public void ShiftWasHeld(bool ctrl)
        {
            if (!ctrl) LockOn = false;
        }

        /// <summary>
        /// Back to the power-on state: LOCK and CAPS off.
        /// </summary>
        /// <remarks>
        /// Init (961292 2.asm lines 940-953) clears data memory 00h-3Fh, which holds r4, and writes
        /// 30h to port 2, so both bits and both lamps (P2 bits 6 and 7) start off.
        /// </remarks>
        public void Reset()
        {
            LockOn = false;
            CapsOn = false;
        }
    }
}
