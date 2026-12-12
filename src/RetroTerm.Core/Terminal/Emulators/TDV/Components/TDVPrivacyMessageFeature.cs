//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Buffers;
using RetroTerm.Core.Terminal.Buffer;

namespace RetroTerm.Core.Terminal.Emulators.TDV.Components;

/// <summary>
/// PM, the privacy message, <c>ESC ^ text ESC \</c>: TDV 2215 Functional Specifications section
/// 8.5 (C1 table, PM) and section 7.9.2 ("PM Privacy Message").
/// </summary>
/// <remarks>
/// <para><b>What the manual says, and what each part of this class does about it</b></para>
/// 8.5: "This is an opening sequence for a privacy message string, ST terminates the string. The
/// string will be displayed on the last line of the screen. The last line will be restored and
/// normal operation will resume when the operator pushes the CLEAR key on the keyboard. Only
/// characters in the range &lt;20&gt;-&lt;7E&gt; are accepted in the string between PM and ST."
/// So the last line is saved when the message starts and put back by <see cref="Clear"/>.
///
/// 7.9.2: "ASCII characters of code value less than &lt;20&gt; or higher than &lt;7E&gt; will be
/// ignored." "Unless the message is properly terminated after reaching the last position on the
/// bottom line, the character in this position will be overwritten by subsequent message
/// characters." So the column stops at the last position and each further character lands there.
///
/// 7.9.2: "Characters received after termination of the message will be stored up to the
/// capacity of the receiver buffer and not be processed until after the message has been cleared
/// by the CLEAR key." So from ST to CLEAR every byte is held, and CLEAR hands them back to the
/// input loop in the order they came.
///
/// <para><b>What the manual does not say (BUGS.md B53)</b></para>
/// How big the receiver buffer is, so nothing is dropped here; whether the last line is blanked
/// before the message is written (it is: the message "replaces" the line, and the line is
/// "restored" afterwards); and what an ESC followed by anything but a backslash means inside the
/// string. ESC is below &lt;20&gt;, so it is ignored like any other control code, and the byte after
/// it is taken as a message character.
///
/// <para><b>Memory</b></para>
/// The held bytes live in a buffer rented from <see cref="ArrayPool{T}.Shared"/> that doubles as
/// it fills, and goes back to the pool when CLEAR has replayed it. The saved line is one
/// <see cref="TerminalCell"/> array per message.
/// </remarks>
public sealed class TDVPrivacyMessageFeature
{
    private const byte Escape = 0x1B;
    private const byte Backslash = 0x5C;

    private readonly TDVEmulatorBase _emulator;

    private Phase _phase;
    private bool _escapeSeen;
    private int _column;
    private TerminalCell[]? _savedLine;
    private int _savedRow;
    private byte[]? _held;
    private int _heldLength;

    // The cursor before the message, for a model whose cursor goes onto the message line.
    private int _savedCursorRow;
    private int _savedCursorColumn;

    /// <summary>
    /// Where the privacy message is in its life.
    /// </summary>
    private enum Phase
    {
        /// <summary>
        /// No message: input goes on as usual.
        /// </summary>
        None,

        /// <summary>
        /// Between PM and ST: bytes are message text.
        /// </summary>
        Receiving,

        /// <summary>
        /// After ST, until CLEAR: the message is on screen and input is held.
        /// </summary>
        Shown,
    }

    /// <summary>
    /// Creates the feature for one emulator.
    /// </summary>
    /// <param name="emulator">
    /// The emulator whose last line the message is written on.
    /// </param>
    public TDVPrivacyMessageFeature(TDVEmulatorBase emulator)
    {
        _emulator = emulator ?? throw new ArgumentNullException(nameof(emulator));
    }

    /// <summary>
    /// True from PM until CLEAR: a message is being received or is on the screen.
    /// </summary>
    public bool IsActive => _phase != Phase.None;

    /// <summary>
    /// True after ST and before CLEAR: incoming bytes are held, not processed.
    /// </summary>
    public bool IsHoldingInput => _phase == Phase.Shown;

    /// <summary>
    /// How many received bytes are waiting for CLEAR.
    /// </summary>
    public int HeldByteCount => _heldLength;

    /// <summary>
    /// Starts a privacy message: saves the last line and blanks it.
    /// </summary>
    /// <remarks>
    /// Called once ESC ^ has been seen. A PM that arrives while one is already being received
    /// cannot happen (ESC inside the string is ignored); one that arrives while a message is shown
    /// is held with everything else and starts when CLEAR replays it.
    /// </remarks>
    public void Begin()
    {
        TerminalBuffer buffer = _emulator.GetBuffer();
        int width = buffer.Width;
        _savedRow = buffer.Height - 1;
        if (_savedLine == null || _savedLine.Length != width)
        {
            _savedLine = new TerminalCell[width];
        }

        for (int col = 0; col < width; col++)
        {
            _savedLine[col] = buffer[_savedRow, col];
            buffer[_savedRow, col].Clear();
        }

        _column = 0;
        _escapeSeen = false;
        _phase = Phase.Receiving;
        if (_emulator.PrivacyMessageMovesTheCursor)
        {
            _savedCursorRow = _emulator.Cursor.Row;
            _savedCursorColumn = _emulator.Cursor.Column;
            PlaceCursor();
        }

        _emulator.InvalidateScreen();
    }

    /// <summary>
    /// Offers one received byte to the privacy message.
    /// </summary>
    /// <param name="b">
    /// The byte.
    /// </param>
    /// <returns>
    /// True when the byte belonged to the message or was held; false when no message is active.
    /// </returns>
    public bool TryConsume(byte b)
    {
        switch (_phase)
        {
            case Phase.Receiving:
                Receive(b);
                return true;

            case Phase.Shown:
                Hold(b);
                return true;

            default:
                return false;
        }
    }

    /// <summary>
    /// The CLEAR key: puts the last line back and replays the bytes held since ST.
    /// </summary>
    /// <returns>
    /// True when a message was shown and has been removed; false when there was none.
    /// </returns>
    /// <remarks>
    /// 8.5: "The last line will be restored and normal operation will resume when the operator
    /// pushes the CLEAR key". CLEAR during the string, before ST, is not described; it is taken
    /// to remove the message all the same.
    /// </remarks>
    public bool Clear()
    {
        if (_phase == Phase.None)
        {
            return false;
        }

        RestoreLine();
        if (_emulator.PrivacyMessageMovesTheCursor)
        {
            _emulator.Cursor.Row = _savedCursorRow;
            _emulator.Cursor.Column = _savedCursorColumn;
        }

        _phase = Phase.None;
        _escapeSeen = false;

        // Take the held bytes out of the feature BEFORE replaying them: the replay may hold
        // again (another PM among them), and that must go into a fresh buffer, not into the one
        // being read.
        byte[]? held = _held;
        int length = _heldLength;
        _held = null;
        _heldLength = 0;

        if (held != null)
        {
            try
            {
                _emulator.ReplayHeldInput(new ReadOnlySpan<byte>(held, 0, length));
            }
            finally
            {
                ArrayPool<byte>.Shared.Return(held);
            }
        }

        _emulator.InvalidateScreen();
        return true;
    }

    /// <summary>
    /// Drops any message without restoring anything: power on and reset.
    /// </summary>
    public void Reset()
    {
        _phase = Phase.None;
        _escapeSeen = false;
        _column = 0;
        if (_held != null)
        {
            ArrayPool<byte>.Shared.Return(_held);
            _held = null;
        }

        _heldLength = 0;
    }

    private void Receive(byte b)
    {
        if (_escapeSeen)
        {
            _escapeSeen = false;
            if (b == Backslash)
            {
                // ST: the message is complete; from here on input is held until CLEAR.
                _phase = Phase.Shown;
                return;
            }

            // ESC with anything else: the ESC was ignored (below <20>), this byte is text.
        }

        if (b == Escape)
        {
            _escapeSeen = true;
            return;
        }

        if (b < 0x20 || b > 0x7E)
        {
            // 7.9.2: ignored.
            return;
        }

        TerminalBuffer buffer = _emulator.GetBuffer();
        int last = buffer.Width - 1;
        ref TerminalCell cell = ref buffer[_savedRow, _column];
        cell.Clear();
        cell.Codepoint = b;

        // 7.9.2: past the last position, each new character overwrites that position.
        if (_column < last)
        {
            _column++;
        }

        if (_emulator.PrivacyMessageMovesTheCursor)
        {
            PlaceCursor();
        }

        _emulator.InvalidateScreen();
    }

    // The TDV 2200 writes the message through the real cursor (U93 290A sets it, 292D reads it
    // back), so the cursor stands after the last message character until CLEAR.
    private void PlaceCursor()
    {
        _emulator.Cursor.Row = _savedRow;
        _emulator.Cursor.Column = _column;
    }

    private void Hold(byte b)
    {
        if (_held == null)
        {
            _held = ArrayPool<byte>.Shared.Rent(256);
        }
        else if (_heldLength == _held.Length)
        {
            byte[] bigger = ArrayPool<byte>.Shared.Rent(_held.Length * 2);
            Array.Copy(_held, bigger, _heldLength);
            ArrayPool<byte>.Shared.Return(_held);
            _held = bigger;
        }

        _held[_heldLength++] = b;
    }

    private void RestoreLine()
    {
        if (_savedLine == null)
        {
            return;
        }

        TerminalBuffer buffer = _emulator.GetBuffer();
        int width = Math.Min(buffer.Width, _savedLine.Length);
        if (_savedRow >= buffer.Height)
        {
            // The screen shrank while the message was up; the saved row no longer exists.
            return;
        }

        for (int col = 0; col < width; col++)
        {
            buffer[_savedRow, col] = _savedLine[col];
        }
    }
}
