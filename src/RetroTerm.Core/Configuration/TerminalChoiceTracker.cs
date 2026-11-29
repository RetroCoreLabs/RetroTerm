//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Protocols;

namespace RetroTerm.Core.Configuration
{
    /// <summary>
    /// The terminal list a connection form offers for a protocol, and the choice to go back to.
    /// ONE rule for Quick Connect and Manage Connections (Ronny, 22 November 2026: no duplicated
    /// code, as little as possible in the UI).
    /// </summary>
    /// <remarks>
    /// TN3270 carries 3270 records, so its only terminals are the 3270 displays
    /// (<see cref="ConnectionFactory.Ibm3270Displays"/>): the form offers those, the 3278 model 2 first. Every
    /// other protocol offers every stream terminal. Leaving TN3270 puts back the terminal that was
    /// chosen before it, so a quick look at TN3270 does not lose the person's choice.
    /// A line printer connection (a Hercules printer socket) is the same kind of fixed choice: its
    /// one terminal is the line printer (<see cref="ConnectionFactory.LinePrinterTerminal"/>).
    /// </remarks>
    public sealed class TerminalChoiceTracker
    {
        // The protocol whose fixed list the box shows (TN3270 or LinePrinter), or null while it
        // offers every stream terminal.
        private ConnectionFactory.ProtocolType? _fixedFor;

        // The stream terminal chosen before TN3270, to put back when the protocol changes again.
        private string? _before3270;

        /// <summary>
        /// Works out what the terminal box shows after the protocol changed.
        /// </summary>
        /// <param name="protocol">
        /// The protocol now chosen.
        /// </param>
        /// <param name="currentChoice">
        /// The terminal the box shows now.
        /// </param>
        /// <param name="choices">
        /// The terminals to offer, or null when the list stays as it is.
        /// </param>
        /// <param name="select">
        /// The terminal to select, or null to leave the selection alone.
        /// </param>
        public void Update(ConnectionFactory.ProtocolType protocol, string? currentChoice, out string[]? choices, out string? select)
        {
            string[]? fixedList = FixedList(protocol);
            choices = null;
            select = null;

            if (fixedList != null && _fixedFor != protocol)
            {
                // Remember the stream terminal only when leaving the stream list, not when going
                // from one fixed list to the other.
                if (_fixedFor == null)
                {
                    _before3270 = currentChoice;
                }

                choices = fixedList;
                select = ConnectionFactory.EmulatorTypeFor(protocol, currentChoice);
            }
            else if (fixedList == null && _fixedFor != null)
            {
                choices = EmulatorFactory.AvailableEmulators;
                select = _before3270 ?? ConnectionFactory.EmulatorTypeFor(protocol, null);
            }

            _fixedFor = fixedList != null ? protocol : null;
        }

        // The terminals a protocol is fixed to, or null for a protocol that takes any stream
        // terminal.
        private static string[]? FixedList(ConnectionFactory.ProtocolType protocol)
        {
            if (protocol == ConnectionFactory.ProtocolType.TN3270)
            {
                return ConnectionFactory.Ibm3270Displays;
            }

            if (protocol == ConnectionFactory.ProtocolType.LinePrinter)
            {
                return new[] { ConnectionFactory.LinePrinterTerminal };
            }

            return null;
        }
    }
}
