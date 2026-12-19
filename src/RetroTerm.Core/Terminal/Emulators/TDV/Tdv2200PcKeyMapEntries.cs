//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using RetroTerm.Core.Terminal.Input;

namespace RetroTerm.Core.Terminal.Emulators.TDV
{
    /// <summary>
    /// Read access to the shared TDV 2200 PC key map for the desktop program, so Keyboard, Key
    /// Reference can list every key of it instead of a text written by hand (Ronny, 17 December
    /// 2026: "help text for keys auto generated in the window").
    /// </summary>
    /// <remarks>
    /// The map itself is in Tdv2200PcKeyMap.cs, which is generated from the spec and is not edited
    /// by hand; this file only reads it.
    /// </remarks>
    public static class Tdv2200PcKeyMapEntries
    {
        /// <summary>
        /// How many entries the map has.
        /// </summary>
        public static int Count => Tdv2200PcKeyMap.Keys.Length;

        /// <summary>
        /// Reads one entry of the map.
        /// </summary>
        /// <param name="index">
        /// The entry, 0 to Count - 1, in the spec's order.
        /// </param>
        /// <param name="virtualKeyCode">
        /// The PC key, as a Windows virtual-key code.
        /// </param>
        /// <param name="modifiers">
        /// The PC modifiers held with it.
        /// </param>
        /// <param name="position">
        /// The 4580 key position it presses, for example E14.
        /// </param>
        /// <param name="withCtrl">
        /// True when the 4580 key is pressed with its Ctrl held.
        /// </param>
        public static void Get(int index, out int virtualKeyCode, out KeyModifiers modifiers, out string position, out bool withCtrl)
        {
            Tdv2200PcKey key = Tdv2200PcKeyMap.Keys[index];
            virtualKeyCode = key.VirtualKeyCode;
            modifiers = key.Modifiers;
            position = key.Position;
            withCtrl = key.WithCtrl;
        }
    }
}
