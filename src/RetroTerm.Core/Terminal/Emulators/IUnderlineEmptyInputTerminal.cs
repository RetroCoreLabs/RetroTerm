//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

namespace RetroTerm.Core.Terminal.Emulators
{
    /// <summary>
    /// A terminal that can draw the underscore of an underlined input field across its empty
    /// positions too: the per-connection setting "underline empty input fields" (Ronny,
    /// 30 November 2026; HostConfiguration.Ibm3270UnderlineEmptyInputFields).
    /// </summary>
    /// <remarks>
    /// <para>
    /// Without it a blank or a null draws no glyph, and so no underscore either
    /// (TerminalRenderer skips them), which leaves an empty underlined input field with no line at
    /// all. With it, every blank or null position of an UNPROTECTED field whose highlight is
    /// underscore is drawn with the bar. Protected fields are not changed.
    /// </para>
    /// <para>
    /// No IBM manual held says what a real 3279 draws for a null under an underscore highlight
    /// (Ibm3270UnderscoreRenderTests); this is a choice for the person at the screen, off unless
    /// the connection asks for it.
    /// </para>
    /// </remarks>
    public interface IUnderlineEmptyInputTerminal
    {
        /// <summary>
        /// Gets or sets whether empty positions of an underlined input field draw the underscore.
        /// Stored on any thread; takes effect at the next repaint of the screen.
        /// </summary>
        bool UnderlineEmptyInputFields { get; set; }

        /// <summary>
        /// Draws the screen again with the current setting. Call on the session thread.
        /// </summary>
        void RepaintForUnderlineSetting();
    }
}
