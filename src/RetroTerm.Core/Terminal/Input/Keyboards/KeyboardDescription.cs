//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

namespace RetroTerm.Core.Terminal.Input.Keyboards
{
    /// <summary>
    /// What kind of key a cap is, which decides its colour on screen.
    /// </summary>
    public enum KeyRole
    {
        /// <summary>
        /// A key that types a character.
        /// </summary>
        Character,

        /// <summary>
        /// A key that sends to the host (Enter, PF, PA, Clear on a 3270).
        /// </summary>
        Attention,

        /// <summary>
        /// A local editing or cursor key.
        /// </summary>
        Edit,

        /// <summary>
        /// Shift, Alt, Lock.
        /// </summary>
        Modifier,

        /// <summary>
        /// A key that is on the real keyboard but does nothing in RetroTerm.
        /// </summary>
        Blank,
    }

    /// <summary>
    /// The modifier a key latches when pressed on screen.
    /// </summary>
    public enum KeyLatch
    {
        /// <summary>
        /// Not a modifier.
        /// </summary>
        None,

        /// <summary>
        /// Shift for the next key.
        /// </summary>
        Shift,

        /// <summary>
        /// Alt for the next key: on the 3278 it reaches the function printed on the key front.
        /// </summary>
        Alt,

        /// <summary>
        /// Shift until pressed again (the 3278 Lock key).
        /// </summary>
        Lock,

        /// <summary>
        /// Num Lock: on, the number pad types its digits; off, it presses the cursor function
        /// printed under the digit (KB 3270 Plus).
        /// </summary>
        NumLock,

        /// <summary>
        /// Scroll Lock: a lock with a lamp and no 3270 meaning known here (KB 3270 Plus).
        /// </summary>
        ScrollLock,
    }

    /// <summary>
    /// A picture printed on a key instead of (or beside) a word. Drawn by the keyboard control as
    /// lines, because no font has most of them.
    /// </summary>
    public enum KeySymbol
    {
        /// <summary>
        /// No picture.
        /// </summary>
        None,

        /// <summary>
        /// The 3278 Print key: two small boxes joined by a line (GA27-2890-4 p. 3-37).
        /// </summary>
        Print,

        /// <summary>
        /// The 3278 Click key: a box with a triangle in it (GA27-2890-4 p. 3-39).
        /// </summary>
        Click,

        /// <summary>
        /// A padlock: the 3278 Lock key (p. 3-8) and the KB 3270 Plus Caps Lock.
        /// </summary>
        Padlock,

        /// <summary>
        /// An outlined arrow pointing up: Shift.
        /// </summary>
        Shift,

        /// <summary>
        /// An arrow to a bar on the right: Tab.
        /// </summary>
        Tab,

        /// <summary>
        /// An arrow to a bar on the left: Back Tab (GA27-2890-4 p. 3-29).
        /// </summary>
        BackTab,

        /// <summary>
        /// A line down, then an arrow to the left: New Line.
        /// </summary>
        NewLine,

        /// <summary>
        /// A small rounded square with a mark in its corner: Home (GA27-2890-4 p. 3-30).
        /// </summary>
        Home,

        /// <summary>
        /// The 3278 Insert Mode key: a caret over a solid dot (Figure 3-2).
        /// </summary>
        Insert,

        /// <summary>
        /// The 3278 Delete key: a solid dot struck through (Figure 3-2).
        /// </summary>
        Delete,

        /// <summary>
        /// The KB 3270 Plus Ins key: a small a under a caret like a triangle (Ronny's photo).
        /// </summary>
        InsertA,

        /// <summary>
        /// The KB 3270 Plus Del key: a small a struck through (Ronny's photo).
        /// </summary>
        DeleteA,

        /// <summary>
        /// An outlined arrow pointing down: the 3278 Data Entry Numeric Shift key (GA27-2890-4
        /// p. 3-18).
        /// </summary>
        NumericShift,

        /// <summary>
        /// Double-speed move cursor left: one line with two arrow heads one behind the other,
        /// printed on the front of the 3278 cursor-left key (GA27-2890-4 p. 2-4, Figure 3-2 p. 3-5,
        /// p. 3-30).
        /// </summary>
        DoubleSpeedLeft,

        /// <summary>
        /// Double-speed move cursor right (GA27-2890-4 p. 2-5, Figure 3-2, p. 3-30).
        /// </summary>
        DoubleSpeedRight,
    }

    /// <summary>
    /// The colour of a key cap when it is not the one its <see cref="KeyRole"/> gives.
    /// </summary>
    public enum KeyFace
    {
        /// <summary>
        /// The colour of the key's role.
        /// </summary>
        ByRole,

        /// <summary>
        /// The off-white of the typing keys on the KB 3270 Plus (Ronny's photo).
        /// </summary>
        White,

        /// <summary>
        /// The light grey of the function keys on the KB 3270 Plus (Ronny's photo).
        /// </summary>
        Grey,

        /// <summary>
        /// Blue. No keyboard uses it since 28 November 2026: the KB 3270 Plus photo shows the PF
        /// keys grey, and GA27-2890-4 makes no 3278 key cap blue (blue is only lettering there).
        /// </summary>
        Blue,

        /// <summary>
        /// The PF1 to PF12 keys of the KB 3270 Plus: grey as on Ronny's photo, or blue when
        /// Preferences say so (Ronny, 28 November 2026). The drawing code decides which.
        /// </summary>
        Kb3270PlusPf,

        /// <summary>
        /// The charcoal of every 3278 key that is not a character key (GA27-2890-4: character
        /// keys white, all other keys charcoal, with white legends).
        /// </summary>
        Charcoal,
    }

    /// <summary>
    /// A lamp in a key cap, and which lock it shows.
    /// </summary>
    public enum KeyIndicator
    {
        /// <summary>
        /// No lamp.
        /// </summary>
        None,

        /// <summary>
        /// Lit while Caps Lock (the shift lock) is on.
        /// </summary>
        CapsLock,

        /// <summary>
        /// Lit while Num Lock is on.
        /// </summary>
        NumLock,

        /// <summary>
        /// Lit while Scroll Lock is on.
        /// </summary>
        ScrollLock,
    }

    /// <summary>
    /// One key cap on an on-screen keyboard: where it is, what is printed on it, and what it does.
    /// </summary>
    /// <remarks>
    /// Position and size are in key units (1 = one ordinary letter key). What it does is either
    /// text to type or a key name pressed through the terminal's one key table
    /// (<see cref="INamedKeyTerminal"/>), so a click does exactly what SENDKEY does.
    /// </remarks>
    public sealed class KeyCap
    {
        /// <summary>
        /// Creates a key cap.
        /// </summary>
        /// <param name="x">
        /// Left edge, in key units.
        /// </param>
        /// <param name="y">
        /// Top edge, in key units (row).
        /// </param>
        /// <param name="width">
        /// Width in key units.
        /// </param>
        /// <param name="legend">
        /// The main legend.
        /// </param>
        public KeyCap(double x, double y, double width, string legend)
        {
            X = x;
            Y = y;
            Width = width;
            Legend = legend;
        }

        /// <summary>
        /// Left edge, in key units.
        /// </summary>
        public double X { get; }

        /// <summary>
        /// Top edge, in key units.
        /// </summary>
        public double Y { get; }

        /// <summary>
        /// Width in key units.
        /// </summary>
        public double Width { get; }

        /// <summary>
        /// Height in key units; 1 unless the key spans rows.
        /// </summary>
        public double Height { get; set; } = 1.0;

        /// <summary>
        /// The main legend, printed in the middle (or at the bottom when there is a top legend).
        /// </summary>
        public string Legend { get; }

        /// <summary>
        /// The legend printed at the top: the shifted character.
        /// </summary>
        public string? TopLegend { get; set; }

        /// <summary>
        /// The legend printed on the key front: the function reached with Alt (3278), or a
        /// second legend the source drawing shows.
        /// </summary>
        public string? FrontLegend { get; set; }

        /// <summary>
        /// The colour family.
        /// </summary>
        public KeyRole Role { get; set; } = KeyRole.Character;

        /// <summary>
        /// The cap colour, when the keyboard's own colours are not the role colours.
        /// </summary>
        public KeyFace Face { get; set; } = KeyFace.ByRole;

        /// <summary>
        /// A picture drawn in place of the main legend. <see cref="Legend"/> still names the key.
        /// </summary>
        public KeySymbol Symbol { get; set; } = KeySymbol.None;

        /// <summary>
        /// A picture drawn where the top legend goes (the padlock above "Caps Lock").
        /// </summary>
        public KeySymbol TopSymbol { get; set; } = KeySymbol.None;

        /// <summary>
        /// A picture drawn on the key front, in place of a front legend (the 3278 Home square).
        /// </summary>
        public KeySymbol FrontSymbol { get; set; } = KeySymbol.None;

        /// <summary>
        /// A second shifted character printed at the top RIGHT of the cap (the KB 3270 Plus
        /// bracket keys carry four characters).
        /// </summary>
        public string? TopRightLegend { get; set; }

        /// <summary>
        /// A second plain character printed at the bottom RIGHT of the cap.
        /// </summary>
        public string? RightLegend { get; set; }

        /// <summary>
        /// True when the top legend is printed in blue (the numbers on the 3278 Keypunch Layout
        /// letter keys, GA27-2890-4 Figure 3-4).
        /// </summary>
        public bool BlueTopLegend { get; set; }

        /// <summary>
        /// True when the front legend or front symbol is printed in blue (the 3278 double-speed
        /// cursor arrows, GA27-2890-4 Figure 3-2).
        /// </summary>
        public bool BlueFront { get; set; }

        /// <summary>
        /// The lamp in this cap, if any.
        /// </summary>
        public KeyIndicator Indicator { get; set; } = KeyIndicator.None;

        /// <summary>
        /// Where the lamp sits, as a fraction of the cap's width from its left edge.
        /// </summary>
        public double IndicatorX { get; set; } = 0.85;

        /// <summary>
        /// Where the lamp sits, as a fraction of the cap's height from its top edge.
        /// </summary>
        public double IndicatorY { get; set; } = 0.18;

        /// <summary>
        /// How far the key's FIRST row reaches further left than the rest, in key units: the
        /// KB 3270 Plus Enter (Return) key is an upside-down L. 0 for an ordinary key.
        /// </summary>
        public double TopRowExtendsLeft { get; set; }

        /// <summary>
        /// A number pad key: with Num Lock off it presses <see cref="NumLockOffPress"/>, or does
        /// nothing when that is null (a PC function such as PgUp that a 3270 has no key for).
        /// </summary>
        public bool IsPadKey { get; set; }

        /// <summary>
        /// The key name pressed by a pad key while Num Lock is off.
        /// </summary>
        public string? NumLockOffPress { get; set; }

        /// <summary>
        /// The modifier this key latches, or None.
        /// </summary>
        public KeyLatch Latch { get; set; } = KeyLatch.None;

        /// <summary>
        /// Text typed without Shift, or null.
        /// </summary>
        public string? Types { get; set; }

        /// <summary>
        /// Text typed with Shift, or null to type <see cref="Types"/> again.
        /// </summary>
        public string? ShiftTypes { get; set; }

        /// <summary>
        /// The key name pressed (without the family), or null.
        /// </summary>
        public string? Press { get; set; }

        /// <summary>
        /// The key name pressed with Shift, or null to use <see cref="Press"/>.
        /// </summary>
        public string? ShiftPress { get; set; }

        /// <summary>
        /// The key name pressed with Alt (the front legend), or null when Alt does nothing here.
        /// </summary>
        public string? AltPress { get; set; }

        /// <summary>
        /// Works out what one on-screen press does.
        /// </summary>
        /// <param name="shift">
        /// Shift (or Lock) is latched.
        /// </param>
        /// <param name="alt">
        /// Alt is latched.
        /// </param>
        /// <param name="keyName">
        /// The key name to press, or null.
        /// </param>
        /// <param name="text">
        /// The text to type, or null.
        /// </param>
        /// <returns>
        /// False when the press does nothing (a blank key, or Alt on a key with no Alt function).
        /// </returns>
        public bool ResolvePress(bool shift, bool alt, out string? keyName, out string? text)
        {
            return ResolvePress(shift, alt, numLockOff: false, out keyName, out text);
        }

        /// <summary>
        /// Works out what one on-screen press does, with the Num Lock state.
        /// </summary>
        /// <param name="shift">
        /// Shift (or Lock) is latched.
        /// </param>
        /// <param name="alt">
        /// Alt is latched.
        /// </param>
        /// <param name="numLockOff">
        /// Num Lock is off, so a pad key presses its cursor function.
        /// </param>
        /// <param name="keyName">
        /// The key name to press, or null.
        /// </param>
        /// <param name="text">
        /// The text to type, or null.
        /// </param>
        /// <returns>
        /// False when the press does nothing.
        /// </returns>
        public bool ResolvePress(bool shift, bool alt, bool numLockOff, out string? keyName, out string? text)
        {
            keyName = null;
            text = null;

            if (numLockOff && IsPadKey)
            {
                keyName = NumLockOffPress;
                return keyName != null;
            }

            if (alt)
            {
                // Alt reaches only the front function; it never falls back to the plain key, as
                // on the 3278 (GA27-2890-4 page 3-7: the ALT function works only while ALT is held).
                keyName = AltPress;
                return keyName != null;
            }

            if (Press != null)
            {
                keyName = shift && ShiftPress != null ? ShiftPress : Press;
                return true;
            }

            if (Types != null)
            {
                text = shift && ShiftTypes != null ? ShiftTypes : Types;
                return true;
            }

            return false;
        }
    }

    /// <summary>
    /// A whole on-screen keyboard: its keys and the key family their names belong to.
    /// </summary>
    public sealed class KeyboardDescription
    {
        /// <summary>
        /// Creates a description.
        /// </summary>
        /// <param name="id">
        /// A short stable id, for remembering the choice.
        /// </param>
        /// <param name="name">
        /// The name shown to the person.
        /// </param>
        /// <param name="family">
        /// The key family of the key names (IBM, TDV, VT).
        /// </param>
        /// <param name="keys">
        /// The keys.
        /// </param>
        public KeyboardDescription(string id, string name, string family, IReadOnlyList<KeyCap> keys)
        {
            Id = id;
            Name = name;
            Family = family;
            Keys = keys;

            double w = 0, h = 0;
            for (int i = 0; i < keys.Count; i++)
            {
                double r = keys[i].X + keys[i].Width;
                double b = keys[i].Y + keys[i].Height;
                if (r > w) w = r;
                if (b > h) h = b;
            }

            Width = w;
            Height = h;
        }

        /// <summary>
        /// A short stable id.
        /// </summary>
        public string Id { get; }

        /// <summary>
        /// The name shown to the person.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// The key family of every key name in this keyboard.
        /// </summary>
        public string Family { get; }

        /// <summary>
        /// The keys.
        /// </summary>
        public IReadOnlyList<KeyCap> Keys { get; }

        /// <summary>
        /// Total width in key units.
        /// </summary>
        public double Width { get; }

        /// <summary>
        /// Total height in key units.
        /// </summary>
        public double Height { get; }
    }

    /// <summary>
    /// A terminal that brings its own on-screen keyboards.
    /// </summary>
    public interface IHasOnScreenKeyboards
    {
        /// <summary>
        /// The keyboards this terminal can show, the usual one first.
        /// </summary>
        IReadOnlyList<KeyboardDescription> OnScreenKeyboards { get; }
    }
}
