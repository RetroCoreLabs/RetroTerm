//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Emulators
{
    /// <summary>
    /// A terminal that can keep the keys typed while its keyboard waits on the host and type them
    /// when the host unlocks it: the per-connection setting "keep keys typed while the keyboard is
    /// locked" (Ronny, 30 November 2026; HostConfiguration.Ibm3270KeepKeysTypedWhileLocked).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Off by default. A real 3278 has no type-ahead: a key pressed while the keyboard is locked is
    /// refused (docs\spec\IBM3270\KEYBOARD.md section 5; decided 22 November 2026), and that stays
    /// the behaviour unless the connection asks for this.
    /// </para>
    /// <para>
    /// When on, the rules are x3270's (Common\kybd.c): keys are kept only while the keyboard waits
    /// on the host, not while an operator error locks it; a Reset with keys kept throws them away
    /// and does nothing else; an operator error while they are typed throws the rest away.
    /// </para>
    /// </remarks>
    public interface ITypeAheadTerminal
    {
        /// <summary>
        /// Gets or sets whether keys typed while the keyboard waits on the host are kept and typed
        /// when it unlocks. Stored on any thread; read on the session thread at each key.
        /// </summary>
        bool KeepKeysTypedWhileLocked { get; set; }
    }
}
