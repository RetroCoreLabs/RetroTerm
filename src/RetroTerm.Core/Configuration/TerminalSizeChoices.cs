//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Globalization;

using RetroTerm.Core.Commands;
using RetroTerm.Core.Protocols;
using RetroTerm.Core.Terminal.Emulators;
using RetroTerm.Core.Terminal.Profiles;

namespace RetroTerm.Core.Configuration
{
    /// <summary>
    /// The screen sizes a connection form offers for a terminal: only what that terminal really
    /// had (Ronny, 23 November 2026).
    /// </summary>
    /// <remarks>
    /// Three kinds of terminal:
    ///  - The IBM 3270 displays (3278, 3279, 3277, 3179, 3180): each model with its own fixed
    ///    screen. The form shows the terminal as its family (IBM-3278) and picks the model with
    ///    the size.
    ///  - A terminal that may follow the window (the profile has TerminalFeatures.HostResize, as
    ///    the VT100, the VT220 and the xterms do): any width and height may be typed in, held to
    ///    the same 1 to 512 limits a host's own resize request is held to (Ronny: "some terminals
    ///    allow free-size, like xterm"). The list is only a set of shortcuts, not a claim about
    ///    the hardware.
    ///  - Every other terminal (the TDVs, the VT52, the Tektronix 4014): its one screen, from its
    ///    profile.
    /// Until this class the form offered the same six sizes for every terminal, a TDV could be
    /// set to 132 x 43, and a 3270 connection ignored the box altogether.
    /// </remarks>
    public static class TerminalSizeChoices
    {
        /// <summary>
        /// The shortcuts offered for a terminal that takes any size: the six the form always
        /// listed.
        /// </summary>
        public static readonly string[] AnySizeShortcuts = { "80x24", "80x25", "132x24", "132x25", "80x43", "80x50" };

        /// <summary>
        /// The name the terminal box shows for every 3278 model; the size box picks the model.
        /// </summary>
        public const string Ibm3278 = "IBM-3278";

        /// <summary>
        /// Whether a terminal type is a 3270 display (ConnectionFactory.Ibm3270Displays) or a
        /// display family (ConnectionFactory.Ibm3270DisplayFamilies).
        /// </summary>
        /// <param name="emulatorType">
        /// The terminal type, as a connection stores it.
        /// </param>
        /// <returns>
        /// True for IBM-3278 and IBM-3278-2 to IBM-3278-5, the same for the 3279, and IBM-3277,
        /// IBM-3277-2, IBM-3179, IBM-3179-2, IBM-3180 and IBM-3180-2, in any case.
        /// </returns>
        public static bool Is3270Display(string? emulatorType)
        {
            return ConnectionFactory.Ibm3270FamilyOf(emulatorType) != null;
        }

        /// <summary>
        /// The sizes to offer for a terminal type.
        /// </summary>
        /// <param name="emulatorType">
        /// The terminal type, as a connection stores it.
        /// </param>
        /// <returns>
        /// For a 3278, one entry per model, such as "80x24 (model 2)". For a terminal that takes
        /// any size, the shortcuts with the terminal's own size first. Otherwise the terminal's
        /// one size.
        /// </returns>
        public static string[] For(string emulatorType)
        {
            string? family = ConnectionFactory.Ibm3270FamilyOf(emulatorType);
            if (family != null)
            {
                int models = 0;
                for (int i = 0; i < ConnectionFactory.Ibm3270Displays.Length; i++)
                {
                    if (InFamily(i, family))
                    {
                        models++;
                    }
                }

                string[] labels = new string[models];
                int at = 0;
                for (int i = 0; i < ConnectionFactory.Ibm3270Displays.Length; i++)
                {
                    if (InFamily(i, family))
                    {
                        labels[at++] = ModelLabel(i);
                    }
                }

                return labels;
            }

            var (width, height) = EmulatorFactory.GetRecommendedSize(emulatorType);
            string own = Format(width, height);
            if (!AllowsAnySize(emulatorType))
            {
                return new[] { own };
            }

            // The terminal's own size first, then the shortcuts that are not that size.
            int count = 1;
            for (int i = 0; i < AnySizeShortcuts.Length; i++)
            {
                if (AnySizeShortcuts[i] != own)
                {
                    count++;
                }
            }

            string[] list = new string[count];
            list[0] = own;
            int next = 1;
            for (int i = 0; i < AnySizeShortcuts.Length; i++)
            {
                if (AnySizeShortcuts[i] != own)
                {
                    list[next++] = AnySizeShortcuts[i];
                }
            }

            return list;
        }

        /// <summary>
        /// Whether any width and height may be typed in for a terminal type.
        /// </summary>
        /// <param name="emulatorType">
        /// The terminal type, as a connection stores it.
        /// </param>
        /// <returns>
        /// True when the terminal's profile has TerminalFeatures.HostResize; false for a 3278 and
        /// for an unknown type.
        /// </returns>
        public static bool AllowsAnySize(string emulatorType)
        {
            if (Is3270Display(emulatorType))
            {
                return false;
            }

            try
            {
                return EmulatorFactory.GetProfile(emulatorType).Supports(TerminalFeatures.HostResize);
            }
            catch (NotSupportedException)
            {
                return false;
            }
        }

        /// <summary>
        /// Whether a size may be typed into the size box for a terminal type: any terminal that
        /// takes any size (<see cref="AllowsAnySize"/>), and a 3278 or 3279, whose screen may be
        /// made larger than its model's (Ibm3270Emulator's three-argument constructor; the 3277,
        /// 3179 and 3180 may not, Ibm3270Emulator.CheckScreenSize). For a display the list is
        /// still its models; a typed size is read by <see cref="Read3278Size"/>.
        /// </summary>
        /// <param name="emulatorType">
        /// The terminal type, as a connection stores it.
        /// </param>
        /// <returns>
        /// True when the box should be editable.
        /// </returns>
        public static bool AcceptsTypedSize(string emulatorType)
        {
            string? family = ConnectionFactory.Ibm3270FamilyOf(emulatorType);
            return AllowsAnySize(emulatorType) || family == "IBM-3278" || family == "IBM-3279";
        }

        /// <summary>
        /// Reads what was typed or picked in a 3278's size box: a model entry picks that model;
        /// a size that is exactly a model's own screen picks that model; any other size is a
        /// screen larger than the current model's, checked by the emulator's own limits
        /// (ConnectionFactory.CheckIbm3270ScreenSize).
        /// </summary>
        /// <param name="text">
        /// The text in the box.
        /// </param>
        /// <param name="currentModel">
        /// The display the connection has now, one of ConnectionFactory.Ibm3270Displays; a larger
        /// screen keeps it, and only a model of its family is picked.
        /// </param>
        /// <param name="model">
        /// The model to store.
        /// </param>
        /// <param name="screenSize">
        /// The screen to store, such as "100x50", or null for the model's own.
        /// </param>
        /// <returns>
        /// Null when the text is a screen this terminal can have, else why not.
        /// </returns>
        public static string? Read3278Size(string? text, string currentModel, out string model, out string? screenSize)
        {
            model = ConnectionFactory.EmulatorTypeFor(ConnectionFactory.ProtocolType.TN3270, currentModel);
            screenSize = null;

            string family = ConnectionFactory.Ibm3270FamilyOf(model)!;
            string? picked = ModelFor(text, family);
            if (picked != null)
            {
                model = picked;
                return null;
            }

            if (!ConnectionFactory.TryReadScreenSize(text, out int columns, out int rows))
            {
                return "a screen size is columns x rows, such as 100x50";
            }

            string typed = Format(columns, rows);
            for (int i = 0; i < ConnectionFactory.Ibm3270Displays.Length; i++)
            {
                if (InFamily(i, family) && ConnectionFactory.Ibm3270DisplaySizes[i] == typed)
                {
                    model = ConnectionFactory.Ibm3270Displays[i];
                    return null;
                }
            }

            string? problem = ConnectionFactory.CheckIbm3270ScreenSize(model, typed, out _, out _);
            if (problem != null)
            {
                return problem;
            }

            screenSize = typed;
            return null;
        }

        /// <summary>
        /// The size-box entry for a 3270 display.
        /// </summary>
        /// <param name="emulatorType">
        /// One of ConnectionFactory.Ibm3270Displays.
        /// </param>
        /// <returns>
        /// Such as "132x27 (model 5)", or null when the type is not a display.
        /// </returns>
        public static string? LabelFor3278(string emulatorType)
        {
            for (int i = 0; i < ConnectionFactory.Ibm3270Displays.Length; i++)
            {
                if (string.Equals(emulatorType, ConnectionFactory.Ibm3270Displays[i], StringComparison.OrdinalIgnoreCase))
                {
                    return ModelLabel(i);
                }
            }

            return null;
        }

        /// <summary>
        /// The display a size-box entry picks within a family.
        /// </summary>
        /// <param name="label">
        /// An entry from <see cref="For"/> for a display.
        /// </param>
        /// <param name="familyOrDisplay">
        /// The family the box shows (such as IBM-3279), or a display of it.
        /// </param>
        /// <returns>
        /// The display, such as IBM-3279-5, or null when the entry is not a model of that family.
        /// </returns>
        public static string? ModelFor(string? label, string familyOrDisplay)
        {
            string? family = ConnectionFactory.Ibm3270FamilyOf(familyOrDisplay);
            if (family == null)
            {
                return null;
            }

            for (int i = 0; i < ConnectionFactory.Ibm3270Displays.Length; i++)
            {
                if (InFamily(i, family) && label == ModelLabel(i))
                {
                    return ConnectionFactory.Ibm3270Displays[i];
                }
            }

            return null;
        }

        /// <summary>
        /// The display a connection gets when a family is picked in the terminal box: the current
        /// display when it is of that family already, else the family's display with the same model
        /// number (a 3278-4 becomes a 3279-4), else the family's first.
        /// </summary>
        /// <param name="family">
        /// The family picked, one of ConnectionFactory.Ibm3270DisplayFamilies.
        /// </param>
        /// <param name="current">
        /// The display the connection has now, or anything else.
        /// </param>
        /// <returns>
        /// One of ConnectionFactory.Ibm3270Displays.
        /// </returns>
        public static string DisplayForFamily(string family, string? current)
        {
            string? wanted = ConnectionFactory.Ibm3270FamilyOf(family);
            if (wanted == null)
            {
                throw new ArgumentException("'" + family + "' is not a 3270 display family", nameof(family));
            }

            if (current != null && ConnectionFactory.Ibm3270FamilyOf(current) == wanted && current.Length > wanted.Length)
            {
                return ConnectionFactory.EmulatorTypeFor(ConnectionFactory.ProtocolType.TN3270, current);
            }

            if (current != null && ConnectionFactory.Ibm3270FamilyOf(current) != null && current.Length > 2 && current[current.Length - 2] == '-')
            {
                string sameModel = wanted + current.Substring(current.Length - 2);
                for (int i = 0; i < ConnectionFactory.Ibm3270Displays.Length; i++)
                {
                    if (string.Equals(ConnectionFactory.Ibm3270Displays[i], sameModel, StringComparison.OrdinalIgnoreCase))
                    {
                        return ConnectionFactory.Ibm3270Displays[i];
                    }
                }
            }

            return ConnectionFactory.EmulatorTypeFor(ConnectionFactory.ProtocolType.TN3270, wanted);
        }

        // Whether display i of ConnectionFactory.Ibm3270Displays is of a family.
        private static bool InFamily(int i, string family)
        {
            return ConnectionFactory.Ibm3270FamilyOf(ConnectionFactory.Ibm3270Displays[i]) == family;
        }

        /// <summary>
        /// Reads a typed size, columns x rows, such as "100x40".
        /// </summary>
        /// <param name="text">
        /// The text typed or chosen; spaces around the numbers and an upper-case X are accepted.
        /// </param>
        /// <param name="columns">
        /// The columns, when the text is a size.
        /// </param>
        /// <param name="rows">
        /// The rows, when the text is a size.
        /// </param>
        /// <returns>
        /// False when the text is not two whole numbers joined by an x, or either is outside
        /// TerminalEmulatorBase.MinimumHostRequestedSize to MaximumHostRequestedSize (1 to 512).
        /// </returns>
        public static bool TryParse(string? text, out int columns, out int rows)
        {
            // The form is read by the one reader the 3278 screen size uses too.
            if (!ConnectionFactory.TryReadScreenSize(text, out columns, out rows))
            {
                return false;
            }

            return columns >= TerminalEmulatorBase.MinimumHostRequestedSize && columns <= TerminalEmulatorBase.MaximumHostRequestedSize
                && rows >= TerminalEmulatorBase.MinimumHostRequestedSize && rows <= TerminalEmulatorBase.MaximumHostRequestedSize;
        }

        /// <summary>
        /// Writes a size the way a connection stores it.
        /// </summary>
        /// <param name="columns">
        /// The columns.
        /// </param>
        /// <param name="rows">
        /// The rows.
        /// </param>
        /// <returns>
        /// Such as "80x24".
        /// </returns>
        public static string Format(int columns, int rows)
        {
            return columns.ToString(CultureInfo.InvariantCulture) + "x" + rows.ToString(CultureInfo.InvariantCulture);
        }

        private static string ModelLabel(int index)
        {
            string display = ConnectionFactory.Ibm3270Displays[index];
            string model = display.Substring(display.Length - 1);
            return ConnectionFactory.Ibm3270DisplaySizes[index] + " (model " + model + ")";
        }

        /// <summary>
        /// The argument name that carries the auto resize setting on CONNECT, CONNSAVE and
        /// terminal_open.
        /// </summary>
        public const string AutoResizeArgument = "auto_resize";

        /// <summary>
        /// The auto resize argument, declared once for CONNECT, CONNSAVE and terminal_open, so
        /// the script surface and the MCP surface take the same word with the same meaning.
        /// </summary>
        /// <returns>
        /// The parameter declaration.
        /// </returns>
        public static CommandParameter AutoResizeParameter()
        {
            return new CommandParameter(AutoResizeArgument, CommandParameterType.Bool, required: false, defaultValue: null,
                "true: the window decides the columns and rows and the host is told each new size "
                + "(telnet NAWS, SSH window-change); false: the size stays the connection's setting. "
                + "Only for a terminal whose size the host can be told (the VTs and xterms); refused "
                + "for a 3270 and for a fixed-size terminal such as a TDV. Left out: the terminal's "
                + "own default, which is on for those terminals");
        }

        /// <summary>
        /// Whether a terminal type gets the auto resize choice at all: the Manage Connections
        /// checkbox, and the auto_resize argument.
        /// </summary>
        /// <remarks>
        /// Ronny, 24 November 2026: "for 3270, the size is a setting. for some screens, like xterm
        /// and maybe others the host can ask for size we can allow auto resize, but then that is a
        /// checkbox in the connection setup."
        /// The line is the one <see cref="AllowsAnySize"/> already draws: a profile with
        /// TerminalFeatures.HostResize (the VTs that can change size and the xterms). A 3278 is
        /// never offered it (its screen is fixed when the terminal is built, and the host is told
        /// it once in the query reply), nor is a TDV, the VT52 or the Tektronix 4014, which each
        /// had one screen.
        /// </remarks>
        /// <param name="emulatorType">
        /// The terminal type, as a connection stores it.
        /// </param>
        /// <returns>
        /// True when the choice is offered.
        /// </returns>
        public static bool OffersAutoResize(string? emulatorType)
        {
            return emulatorType != null && AllowsAnySize(emulatorType);
        }

        /// <summary>
        /// Whether a running terminal follows the window: the one rule the terminal canvas asks.
        /// </summary>
        /// <remarks>
        /// A terminal that is not offered the choice (no TerminalFeatures.HostResize on its
        /// profile) never follows the window, whatever a connection saved before the checkbox
        /// existed says. Until 28 November 2026 a saved "Follow window" made a TDV grow with the
        /// window; the size box had already been held to the TDV's one screen on 23 November.
        /// For a terminal that is offered it, a connection that says nothing (null) follows the
        /// window, which is what every such connection did before the checkbox.
        /// </remarks>
        /// <param name="profile">
        /// The running terminal's profile, or null when there is no terminal yet.
        /// </param>
        /// <param name="setting">
        /// The connection's auto resize setting, or null when it says nothing.
        /// </param>
        /// <returns>
        /// True when a change of window size should change the columns and rows.
        /// </returns>
        public static bool FollowsWindow(TerminalProfile? profile, bool? setting)
        {
            // No terminal yet means nothing to resize, and true is the harmless answer: the first
            // arrange after one arrives asks again.
            if (profile == null) return setting ?? true;
            if (!profile.Supports(TerminalFeatures.HostResize)) return false;
            return setting ?? true;
        }

        /// <summary>
        /// Reads an auto_resize argument for a terminal type, by the one rule CONNECT, CONNSAVE
        /// and terminal_open share.
        /// </summary>
        /// <param name="emulatorType">
        /// The terminal the connection ends up with.
        /// </param>
        /// <param name="raw">
        /// The argument as given, or null when it was not given.
        /// </param>
        /// <param name="value">
        /// The setting read, or null when the argument was not given.
        /// </param>
        /// <returns>
        /// Null when the argument is accepted, else why it is refused.
        /// </returns>
        public static string? CheckAutoResize(string? emulatorType, string? raw, out bool? value)
        {
            return CheckAutoResize(OffersAutoResize(emulatorType), emulatorType ?? "this terminal", raw, out value);
        }

        /// <summary>
        /// Reads an auto_resize argument for a terminal that is already running, as CONNECT does:
        /// CONNECT keeps the tab's terminal, so the check is against that terminal's profile.
        /// </summary>
        /// <param name="profile">
        /// The running terminal's profile.
        /// </param>
        /// <param name="raw">
        /// The argument as given, or null when it was not given.
        /// </param>
        /// <param name="value">
        /// The setting read, or null when the argument was not given.
        /// </param>
        /// <returns>
        /// Null when the argument is accepted, else why it is refused.
        /// </returns>
        public static string? CheckAutoResize(TerminalProfile profile, string? raw, out bool? value)
        {
            if (profile == null) throw new ArgumentNullException(nameof(profile));
            return CheckAutoResize(profile.Supports(TerminalFeatures.HostResize), profile.Name, raw, out value);
        }

        // The rule both overloads share; terminalName is only for the message.
        private static string? CheckAutoResize(bool offered, string terminalName, string? raw, out bool? value)
        {
            value = null;
            if (raw == null) return null;

            if (!CommandParameterValidation.IsBoolValue(raw))
            {
                return "'" + AutoResizeArgument + "' must be true or false, not '" + raw + "'";
            }

            if (!offered)
            {
                return "'" + AutoResizeArgument + "' is only for a terminal whose size the host can be told (a VT or an xterm); "
                    + terminalName + " keeps its own screen size";
            }

            // The spellings CommandArgs.GetBool reads, which IsBoolValue has just checked.
            value = (bool.TryParse(raw, out bool parsed) && parsed)
                || raw == "1"
                || string.Equals(raw, "on", StringComparison.OrdinalIgnoreCase)
                || string.Equals(raw, "yes", StringComparison.OrdinalIgnoreCase);
            return null;
        }

        /// <summary>
        /// The auto resize line CONNSHOW prints for a stored connection.
        /// </summary>
        /// <param name="emulatorType">
        /// The stored terminal type.
        /// </param>
        /// <param name="setting">
        /// The stored setting.
        /// </param>
        /// <returns>
        /// The value part of the line, without a newline.
        /// </returns>
        public static string DescribeAutoResize(string? emulatorType, bool? setting)
        {
            if (!OffersAutoResize(emulatorType)) return "no (this terminal keeps its own screen size)";
            if (setting == null) return "yes (the terminal's default)";
            return setting.Value ? "yes" : "no";
        }
    }
}
