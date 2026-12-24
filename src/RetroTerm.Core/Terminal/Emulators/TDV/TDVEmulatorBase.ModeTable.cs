//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;

namespace RetroTerm.Core.Terminal.Emulators.TDV;

/// <summary>
/// The TDV models whose manual documents a mode.
/// </summary>
[Flags]
public enum TdvModels
{
    /// <summary>
    /// No model.
    /// </summary>
    None = 0,

    /// <summary>
    /// ND Display Terminal 1200, ND-12054-1.
    /// </summary>
    Tdv1200 = 1,

    /// <summary>
    /// TDV 2200/9 S, User's Guide.
    /// </summary>
    Tdv2200 = 2,

    /// <summary>
    /// TDV 2215, Functional Specifications.
    /// </summary>
    Tdv2215 = 4,
}

public abstract partial class TDVEmulatorBase
{
    /// <summary>
    /// One SM/RM mode this terminal owns: its marker, its number, where the manual gives it, and
    /// what setting or resetting it does.
    /// </summary>
    /// <remarks>
    /// <para><b>Why a table</b></para>
    /// Until 4 December 2026 the same list of numbers was written twice: once in IsNDPrivateMode,
    /// which said whether a number was ours, and once in the switch of HandleNDPrivateSequence,
    /// which acted on it. The two had to be kept in step by hand, and the prefix and final byte
    /// were checked in a third place, in front of both. That third place is where f75c53f found
    /// CSI ? 7 $ p (DECRQM) reaching the plain-mode switch and setting VEM. Now there is one row
    /// per mode, and the one lookup, <see cref="FindMode"/>, checks the final, the marker and the
    /// number together, so a sequence with another final cannot reach a mode handler at all.
    ///
    /// <para><b>Models</b></para>
    /// <see cref="DocumentedIn"/> records which models' documentation gives the mode, and only
    /// those models obey it (compared with <see cref="Model"/>). Until 20 December 2026 every
    /// model obeyed every row except 61; Ronny then chose "obey only the manual". The sources:
    /// TDV 2215 Functional Specifications 8.7.1; for the TDV 2200/9 S its firmware's own mode
    /// table (U32 91BA, read by the SM/RM code at U93 3AD2, which lists 7, 31, 32, 36, 40, 42,
    /// 43, 47, 53, 54, 55, 56, 60, 61, 62, 66, 67, 68, 69, 72, 79, 80 and 86) and the User's Guide
    /// 11.2; for the TDV 1200 ND-12054-1 5.64. <see cref="OnlyWhereDocumented"/> is kept and
    /// defaults to true, so a row that should be obeyed by every model can still say so.
    /// </remarks>
    private readonly struct ModeEntry
    {
        /// <summary>
        /// Creates one row.
        /// </summary>
        /// <param name="marker">
        /// The private marker byte, or zero for the plain (ANSI) form.
        /// </param>
        /// <param name="number">
        /// The mode number.
        /// </param>
        /// <param name="name">
        /// The manual's name for the mode.
        /// </param>
        /// <param name="documentedIn">
        /// The models whose manual gives this mode.
        /// </param>
        /// <param name="section">
        /// The manual sections the row is taken from.
        /// </param>
        /// <param name="apply">
        /// What SM (true) or RM (false) does. A static lambda, so calling it allocates nothing.
        /// </param>
        /// <param name="onlyWhereDocumented">
        /// True (the default) when only the models in <paramref name="documentedIn"/> own the
        /// row; false when every TDV model does.
        /// </param>
        public ModeEntry(byte marker, int number, string name, TdvModels documentedIn, string section, Action<TDVEmulatorBase, bool> apply, bool onlyWhereDocumented = true)
        {
            Marker = marker;
            Number = number;
            Name = name;
            DocumentedIn = documentedIn;
            Section = section;
            Apply = apply;
            OnlyWhereDocumented = onlyWhereDocumented;
        }

        /// <summary>
        /// The private marker byte, or zero for the plain form.
        /// </summary>
        public byte Marker { get; }

        /// <summary>
        /// The mode number.
        /// </summary>
        public int Number { get; }

        /// <summary>
        /// The manual's name for the mode.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// The models whose manual gives this mode. A gate only when
        /// <see cref="OnlyWhereDocumented"/> is set; see the remarks on the struct.
        /// </summary>
        public TdvModels DocumentedIn { get; }

        /// <summary>
        /// True when a model not in <see cref="DocumentedIn"/> does not own this mode at all.
        /// </summary>
        public bool OnlyWhereDocumented { get; }

        /// <summary>
        /// The manual sections the row is taken from.
        /// </summary>
        public string Section { get; }

        /// <summary>
        /// What SM (true) or RM (false) does.
        /// </summary>
        public Action<TDVEmulatorBase, bool> Apply { get; }
    }

    /// <summary>
    /// Which TDV model this emulator is, for the mode rows that only some models own.
    /// </summary>
    /// <remarks>
    /// None here, so an emulator that does not say (a test double) owns only the rows every
    /// model owns. Each real model overrides it.
    /// </remarks>
    public virtual TdvModels Model => TdvModels.None;

    private const byte NoMarker = 0;
    private const byte NdPrivateMarker = (byte)'>';
    private const TdvModels AllModels = TdvModels.Tdv1200 | TdvModels.Tdv2200 | TdvModels.Tdv2215;

    /// <summary>
    /// Every SM/RM mode a TDV owns. A number that is not here is not ours: a plain one goes to
    /// the ANSI modes in TerminalEmulatorBase, a '?' one to DEC's, a '>' one is counted as
    /// unrecognised.
    /// </summary>
    /// <remarks>
    /// <para><b>These numbers come from the manuals, and every one of them used to be wrong</b></para>
    /// Until 11 September 2026 the list held 40, 66, 67, 68 and 69 as PRIVATE modes carrying a '?'
    /// marker, on the authority of two documents in <c>docs\</c> that cite no source. All five were
    /// a different switch in the real manuals - 40 is the printer code format, 67 the XON/XOFF
    /// handshake, 68 the cursor type, 69 the printer mode - and 66, the only right number, had its
    /// polarity and its marker wrong. The whole story, with sections quoted, is in
    /// <c>docs\TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md</c>.
    ///
    /// <para><b>The ND modes carry no '?'. They are ANSI modes, or they carry '>'</b></para>
    /// TDV 2215 Functional Specifications section 8.7.1 lists them as plain SM/RM parameter values;
    /// ND Display Terminal 1200 section 5.64 splits them into an ANSI table, a DEC-compatible '?'
    /// table that uses DEC's own numbers, and an ND private '>' table. Nothing here is claimed for
    /// the '?' marker: the DEC-compatible modes are DEC's and the base class already owns them.
    ///
    /// <para><b>Why the plain numbers cannot collide with real ANSI modes</b></para>
    /// ECMA-48's own mode numbers stop in the low twenties. 31 and up are all above that. Mode 7
    /// is the exception and is the same switch in both: ECMA-48 mode 7 is VEM too.
    ///
    /// <para><b>One behaviour, one place</b></para>
    /// The wrap modes and the smooth scroll route into the flags TerminalEmulatorBase already
    /// keeps, rather than growing a second copy on the TDV side. That is the whole reason "NDBLWM"
    /// and "NDELWM" had drifted into meaning "blink" and "enhanced blink" - two dead fields nothing
    /// ever read, sitting beside working flags that did the real job.
    /// </remarks>
    private static readonly ModeEntry[] s_modes =
    [
        // ---- ND private modes, CSI > n h / l. ND-12054-1 section 5.64, third table (pages 105, 106).
        new(NdPrivateMarker, 1, "NDBLWM Beginning of Line Wrap", TdvModels.Tdv1200, "ND-12054-1 5.64",
            // SET wraps to the preceding line.
            static (t, set) => t.ReverseWrapMode = set),
        new(NdPrivateMarker, 2, "NDELWM End of Line Wrap", TdvModels.Tdv1200, "ND-12054-1 5.64",
            // SET wraps, RESET stops at the margin.
            static (t, set) => t.SetEndOfLineWrap(set)),
        new(NdPrivateMarker, 3, "Roll/page", TdvModels.Tdv1200, "ND-12054-1 5.64",
            // RESET is ROLL, SET is PAGE.
            static (t, set) => t.PageMode = set),
        new(NdPrivateMarker, 4, "Key click", TdvModels.Tdv1200, "ND-12054-1 5.64",
            // RESET is DISABLE, SET is ENABLE - and the 2215's own number for this switch (53)
            // runs the OTHER WAY. See the remarks on KeyClickEnabled.
            static (t, set) => t.KeyClickEnabled = set),
        new(NdPrivateMarker, 5, "PUSH-key label", TdvModels.Tdv1200, "ND-12054-1 5.64",
            // RESET is labels ON, SET is labels OFF.
            static (t, set) => t.PushKeyLabelsHidden = set),
        new(NdPrivateMarker, 6, "PROGRAM-key label", TdvModels.Tdv1200, "ND-12054-1 5.64",
            // RESET is labels ON, SET is labels OFF.
            static (t, set) => t.ProgramKeyLabelsHidden = set),
        new(NdPrivateMarker, 7, "Decimal separator", TdvModels.Tdv1200, "ND-12054-1 5.64",
            // THREE positions, not two - see StepDecimalSeparatorMode.
            static (t, set) => t.StepDecimalSeparatorMode(set)),

        // ---- Plain (ANSI) modes, CSI n h / l. TDV 2215 section 8.7.1 and ND-12054-1 5.64 first table.
        new(NoMarker, 7, "VEM Vertical Editing Mode", TdvModels.Tdv1200 | TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 8.7.1, ND-12054-1 5.64, 2200/9 S firmware table 91BA",
            // RESET is FOLLOWING, SET is PRECEDING: 2215 8.7.1 (RM FOL, 1.SM PRE) and ND-12054-1
            // 5.64 (Reset FOLLOWING, Set PRECEDING) agree. ND-12054-1 chapter 4.4 prints the
            // opposite; the two tables are followed and the conflict is BUGS.md B49.
            static (t, set) => t.VerticalEditingPreceding = set),
        new(NoMarker, 31, "BOL Beginning of Line Wrap", TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 8.7.1, 2200/9 S firmware table 91BA",
            // The 2215's number for NDBLWM.
            static (t, set) => t.ReverseWrapMode = set),
        new(NoMarker, 32, "CR Cursor Return", TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 8.7.1, 2200/9 S firmware table 91BA",
            // RESET is CR, SET is CRLF. That is LNM's meaning under the 2215's own number: whether
            // a carriage return also moves down a line. DEC calls it mode 20 and this program
            // already keeps the flag, so the two numbers meet on one state rather than this model
            // growing a second copy that could disagree with the first.
            static (t, set) => t.NewLineMode = set),
        new(NoMarker, 36, "EOL End of Line Wrap", TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 8.7.1, 2200/9 S firmware table 91BA",
            // A real TDV2200 termcap sets this.
            static (t, set) => t.SetEndOfLineWrap(set)),
        new(NoMarker, 47, "RPM Roll/Page", TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 8.7.1, 2200/9 S firmware table 91BA",
            // RESET is ROLL, SET is PAGE. Same switch as ND private mode 3, and the same way round.
            static (t, set) => t.PageMode = set),
        new(NoMarker, 53, "KC Key Click", TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 8.7.1, 2200/9 S firmware table 91BA",
            // RESET is ON, SET is OFF. THE POLARITY IS INVERTED HERE, and it is not a slip.
            // Section 8.7.1's table gives 53 as RM = ON, 1.SM = OFF, while ND-1200 section 5.64
            // gives its own mode 4 as RESET = DISABLE, SET = ENABLE. Two manuals, one switch,
            // opposite directions, so each sequence is written with ITS OWN manual's polarity and
            // they meet in one flag.
            static (t, set) => t.KeyClickEnabled = !set),
        new(NoMarker, 54, "MB Margin Bell", TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 8.7.1, 2200/9 S firmware table 91BA, measured 23 December 2026",
            // RM is ON, 1.SM is OFF, like the key click and auto repeat. Measured on the 9 S
            // firmware: CSI 54 h stops the margin bell, CSI 54 l brings it back.
            static (t, set) => t.MarginBellEnabled = !set),
        new(NoMarker, 55, "AR Auto Repeat", TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 8.7.1, 2200/9 S firmware table 91BA",
            // RM is ON, 1.SM is OFF. Inverted, like the key click, and for the same reason: the
            // 2215's table names the ordinary state first. DEC's own number for this switch is
            // private mode 8, DECARM, where SET means repeat - so the two run opposite ways and
            // both are obeyed.
            static (t, set) => t.AutoRepeatKeys = !set),
        new(NoMarker, 60, "RT Roll Type", TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 8.7.1, 2200/9 S firmware table 91BA",
            // RESET is STEP, SET is SMOOTH.
            static (t, set) => t.SmoothScrollMode = set),
        new(NoMarker, 61, "CLL Clear Lamps", TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 4.2.10 and 8.7.1, 2200/9 S firmware table 91BA",
            // RESET is BOTH, 1.SM is KEY, 2.SM is SYN: which of the CLEAR key and SYN clear the
            // keyboard lamps L1 to L3.
            // The 2215's manual gives it and so does the 2200/9 S firmware's mode table (91BA,
            // read 20 December 2026); ND-12054-1 5.64 does not, so on the 1200 CSI 61 h goes to
            // the ANSI modes.
            static (t, set) => t.StepClearLampsSwitch(set)),
        new(NoMarker, 62, "GRM Graphic Rendition Mode", TdvModels.Tdv1200 | TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 8.7.1, ND-12054-1 5.64, 2200/9 S firmware table 91BA",
            // RESET is ATTR, 1.SM is UNDERLINE, 2.SM is SGR. THREE positions, and a real PED
            // initialisation string sends it: ESC [ 62;36;66 l.
            static (t, set) => t.StepGraphicRenditionMode(set)),
        new(NoMarker, 66, "EC Extended Control", TdvModels.Tdv1200 | TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 8.7.1 and 3.1, ND-12054-1 5.64 and 8.1, 2200/9 S firmware table 91BA",
            // RESET is the 2115 side. THE POLARITY IS THE OPPOSITE OF WHAT THIS PROGRAM USED TO
            // ASSUME, and it is not an inference. 2215 section 3.1: "When this switch is set to OFF,
            // the terminal works like a TDV 2115 from the host computer's point of view." ND-1200's
            // table gives RESET as "2115 codes" and SET as "N/A", and its section 8.1 spells it out:
            // enter with CSI 66 l, leave with ESC Q.
            //
            // A real TDV2200 termcap proves it independently. Its init string is
            //     ESC [ 62;36;66 l   ESC Q   ESC [ 36;62;62 h   ESC [ 0 m
            // - reset 66, then IMMEDIATELY ESC Q, which is the manual's documented way OUT of 2115
            // mode and is meaningless unless the byte before it went in. A second termcap does the
            // mirror image: ESC Q then ESC [ 66 h.
            static (t, set) => t.Handle2115CompatibilityMode(!set)),
        new(NoMarker, 69, "PM Printer Mode", TdvModels.Tdv2200 | TdvModels.Tdv2215, "2200/9 S firmware table 91BA (5F28), read 23 December 2026; 2215 8.7.1 and its firmware table 3E9A",
            // RESET is LOCAL/REM., each SET one on: REMOTE, LOG, and it stays at LOG, as table 91BA
            // steps 61 and 62 (measured). LOG prints the cursor's row before LF, CR with CRLF, FF
            // and the wrap, and ignores every CSI i (U32 9587, U93 3BAC). The 2215's firmware does
            // the same (36D1, 358E; 2215 7.4.3: "The PM switch can be set to the LOG state ... by
            // the host computer sending SM codes"); its FF in LOG also sends FF to the printer.
            static (t, set) => t.PrinterModeSwitch = !set ? 0 : (t.PrinterModeSwitch < 2 ? t.PrinterModeSwitch + 1 : 2)),
        new(NoMarker, 72, "PFF Printer Form-feed", TdvModels.Tdv2200 | TdvModels.Tdv2215, "2200/9 S firmware table 91BA (5F2F), read 23 December 2026; 2215 4.2.15 and its firmware table 3E9A",
            // RESET is NONE; each SET steps one choice on, NONE, BEFORE, AFTER, BOTH, and stays at
            // BOTH, as table 91BA steps 61 and 62 (measured). Bit 0 is a form feed before a screen
            // print (U32 992C), bit 1 one after it (993E); the 2215's print_screen 3EF0 the same.
            static (t, set) => t.PrinterFormFeed = !set ? 0 : (t.PrinterFormFeed < 3 ? t.PrinterFormFeed + 1 : 3)),
        new(NoMarker, 68, "CT Cursor Type", TdvModels.Tdv2200 | TdvModels.Tdv2215, "2215 8.7.1, 2200/9 S firmware table 91BA",
            // RESET is LINE, SET is BLOCK. Whether the cursor BLINKS is a different switch - the
            // manual puts it among the convenience options that NDRQ report type 3 covers - so the
            // blink of whatever style is current is carried across rather than reset here.
            static (t, set) => t.SetCursorTypeFromModeSixtyEight(set)),
        new(NoMarker, 80, "Numeric pad Function/Numeric", TdvModels.Tdv2200, "TDV 2200/9 S User's Guide 11.2",
            // SET is "Function" mode, RESET is "Numeric". PED's exit ritual resets it.
            static (t, set) => t.NumericPadFunctionMode = set),
    ];

    /// <summary>
    /// Finds the row for one mode number of an SM or RM sequence.
    /// </summary>
    /// <param name="final">
    /// The sequence's final byte. Only 'h' (SM) and 'l' (RM) can find a row.
    /// </param>
    /// <param name="marker">
    /// The private marker byte, or zero.
    /// </param>
    /// <param name="number">
    /// The mode number.
    /// </param>
    /// <returns>
    /// The row's index in the table, or -1 when the mode is not a TDV mode.
    /// </returns>
    /// <remarks>
    /// The final is checked HERE, not by the caller, so that no route into the mode handlers can
    /// skip it. A linear scan of twenty rows: no allocation, and cheaper than hashing.
    /// </remarks>
    /// <param name="model">
    /// The model asking, for rows marked <see cref="ModeEntry.OnlyWhereDocumented"/>.
    /// </param>
    private static int FindMode(char final, byte marker, int number, TdvModels model)
    {
        if (final != 'h' && final != 'l')
        {
            return -1;
        }

        ReadOnlySpan<ModeEntry> modes = s_modes;
        for (int i = 0; i < modes.Length; i++)
        {
            ref readonly ModeEntry entry = ref modes[i];
            if (entry.Number == number && entry.Marker == marker)
            {
                return entry.OnlyWhereDocumented && (entry.DocumentedIn & model) == 0 ? -1 : i;
            }
        }

        return -1;
    }

    /// <summary>
    /// Whether a mode number, with this final and marker, is one of the TDV modes in the table.
    /// </summary>
    /// <param name="final">
    /// The final byte, 'h' or 'l'.
    /// </param>
    /// <param name="mode">
    /// The mode number from the SM or RM parameter list.
    /// </param>
    /// <param name="privateMarker">
    /// The private marker byte the sequence carried, or zero when it carried none.
    /// </param>
    /// <returns>
    /// True when this emulator owns the mode.
    /// </returns>
    protected bool IsNDPrivateMode(char final, int mode, byte privateMarker)
    {
        return FindMode(final, privateMarker, mode, Model) >= 0;
    }

    /// <summary>
    /// Acts on one TDV mode from an SM or RM sequence.
    /// </summary>
    /// <param name="final">
    /// The final byte - 'h' to set, 'l' to reset.
    /// </param>
    /// <param name="mode">
    /// The mode number.
    /// </param>
    /// <param name="privateMarker">
    /// The private marker byte, or zero when the sequence carried none.
    /// </param>
    /// <returns>
    /// True when the mode is in the table and was acted on.
    /// </returns>
    protected virtual bool ApplyTdvMode(char final, int mode, byte privateMarker)
    {
        int index = FindMode(final, privateMarker, mode, Model);
        if (index < 0)
        {
            return false;
        }

        s_modes[index].Apply(this, final == 'h');
        return true;
    }
}
