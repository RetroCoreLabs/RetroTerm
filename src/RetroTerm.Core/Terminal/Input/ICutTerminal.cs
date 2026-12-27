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
    /// One row's run of selected cells, for a cut.
    /// </summary>
    public readonly struct CellRun
    {
        /// <summary>
        /// Initializes a new instance of the <see cref="CellRun"/> struct.
        /// </summary>
        /// <param name="row">
        /// The row, counted from 0 at the top of the screen.
        /// </param>
        /// <param name="firstColumn">
        /// The first column of the run, counted from 0.
        /// </param>
        /// <param name="lastColumn">
        /// The last column of the run, counted from 0, inclusive.
        /// </param>
        public CellRun(int row, int firstColumn, int lastColumn)
        {
            Row = row;
            FirstColumn = firstColumn;
            LastColumn = lastColumn;
        }

        /// <summary>
        /// Gets the row, from 0.
        /// </summary>
        public int Row { get; }

        /// <summary>
        /// Gets the first column, from 0.
        /// </summary>
        public int FirstColumn { get; }

        /// <summary>
        /// Gets the last column, from 0, inclusive.
        /// </summary>
        public int LastColumn { get; }
    }

    /// <summary>
    /// A terminal whose screen can be cut: after the selected text is copied, the selected cells
    /// the operator may type into are blanked (PLAN.md Q5a; Ronny's list of 22 November 2026,
    /// "cut also erases it but only in unprotected fields").
    /// </summary>
    /// <remarks>
    /// The IBM 3270, which does it as x3270's Cut does (RetroIO Display3270.CutCharacter): a
    /// space in each selected cell of an unprotected field, that field marked changed, protected
    /// cells and field attributes left alone. The copy is the caller's, as for Copy; this only
    /// blanks. The window's Cut and the CUT command both come here, so they cannot differ.
    /// </remarks>
    public interface ICutTerminal
    {
        /// <summary>
        /// Blanks the selected cells the operator may type into, on the session thread.
        /// </summary>
        /// <param name="runs">
        /// The selected cells, one run per row.
        /// </param>
        /// <returns>
        /// How many cells were blanked.
        /// </returns>
        int CutCells(IReadOnlyList<CellRun> runs);
    }
}
