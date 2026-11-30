//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

namespace RetroTerm.Core.Terminal.Input
{
    /// <summary>
    /// One button on the special-keys bar: the text on the button and the full SENDKEY name of
    /// the key it presses.
    /// </summary>
    public readonly struct SpecialKey
    {
        /// <summary>
        /// Creates a key for the bar.
        /// </summary>
        /// <param name="label">
        /// The text on the button, as the real keyboard prints it where that is short enough.
        /// </param>
        /// <param name="keyName">
        /// The full key name, family included (IBM.PA1, TDV.HJELP, VT.PF1).
        /// </param>
        /// <param name="sendsBreak">
        /// True for a key that sends a break rather than data (VT.BREAK); the bar greys it out on
        /// a connection that cannot carry a break.
        /// </param>
        public SpecialKey(string label, string keyName, bool sendsBreak = false)
        {
            Label = label;
            KeyName = keyName;
            SendsBreak = sendsBreak;
        }

        /// <summary>
        /// Gets whether the key sends a break to the connection rather than data, so it only works
        /// on a connection that can carry one (telnet; not SSH or a raw socket).
        /// </summary>
        public bool SendsBreak { get; }

        /// <summary>
        /// Gets the text on the button.
        /// </summary>
        public string Label { get; }

        /// <summary>
        /// Gets the full key name, family included (IBM.PA1, TDV.HJELP, VT.PF1). It is handed to
        /// the SENDKEY command unchanged, so a button presses exactly what a script or an MCP call
        /// with the same name presses.
        /// </summary>
        public string KeyName { get; }
    }

    /// <summary>
    /// A terminal that has keys a PC keyboard does not, and says which ones belong on the
    /// special-keys bar between the tab strip and the screen. ONE list per terminal type, kept on
    /// the emulator, so the bar never needs to know which terminal it is showing.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Every name in the list must be a name SENDKEY accepts for this terminal;
    /// SpecialKeysBarTests checks that for every terminal type.
    /// </para>
    /// </remarks>
    public interface ISpecialKeysTerminal
    {
        /// <summary>
        /// The keys for the bar, in the order they are shown.
        /// </summary>
        IReadOnlyList<SpecialKey> SpecialKeys { get; }
    }
}
