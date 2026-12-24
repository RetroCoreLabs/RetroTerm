//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System;
using System.Text;
using RetroTerm.Core.Configuration;
using RetroTerm.Core.Terminal.Buffer;
using RetroTerm.Core.Terminal.Emulators.TDV.Components;
using RetroTerm.Core.Terminal.Parsing;
using RetroTerm.Core.Terminal.Printing;
using RetroTerm.Core.Terminal.Rendering;

namespace RetroTerm.Core.Terminal.Emulators.TDV
{
    /// <summary>
    /// TDV 2200 Terminal Emulator - Complete TDV implementation with built-in 2115 compatibility
    /// 
    /// The TDV 2200 includes:
    /// - Built-in TDV 2115 compatibility mode (CSI ? 40 h/l)
    /// - TDV 2115 C0 control codes (21 codes for basic terminal operations)
    /// - DLE (Direct Line Entry) binary cursor positioning
    /// - Full CSI (Control Sequence Introducer) sequences
    /// - Character set switching (ESC 1-9, ESC N/O, ESC n/o)
    /// - Three-character escape sequences (ESC # 3/4/5/6)
    /// - ND private CSI sequences (0x70-0x7F)
    /// - DCS sequences (PUSH keys, soft keys, UDC)
    /// - Rectangle operations
    /// - Work area operations
    /// - Extended attributes and modes
    /// </summary>
    public class TDV2200Emulator : TDVEmulatorBase, IPeriodicTickSource
    {
        /// <inheritdoc/>
        public override TdvModels Model => TdvModels.Tdv2200;

        /// <summary>
        /// The TDV 2200 decodes NDAAR ('{'), NDRAR ('|') and NDFC ('}') on top of the shared
        /// rectangle finals. See <see cref="TDVEmulatorBase.ExtraRectangleFinals"/>.
        /// </summary>
        protected override TdvRectangleFinals ExtraRectangleFinals =>
            TdvRectangleFinals.AddAttribute | TdvRectangleFinals.RemoveAttribute | TdvRectangleFinals.FillCharacter;

        /// <inheritdoc/>
        public override Profiles.TerminalProfile Profile => TdvProfile;

        /// <inheritdoc/>
        public override Input.TerminalModes GetActiveModes()
        {
            var modes = base.GetActiveModes();
            modes |= Is2115CompatibilityMode ? Input.TerminalModes.TDV2115Mode : Input.TerminalModes.TDV2200Mode;
            // CSI 80 h (User's Guide 11.2). The key mapper decides what it means; section 9.2 makes it
            // count only with Extended Control Mode on, which the mapper reads from TDV2115Mode.
            if (NumericPadFunctionMode) modes |= Input.TerminalModes.TdvNumericPadFunction;
            return modes;
        }

        /// <summary>
        /// The TDV2200's identity. DA reply matches HandleDeviceAttributesQuery below.
        /// </summary>
        public static readonly Profiles.TerminalProfile TdvProfile =
            Profiles.TerminalProfile.ForTdv("TDV2200", "\x1b[?220;0c",
                Profiles.TerminalFeatures.UserDefinedKeys,
                // This switch no longer decides what PC Backspace sends on a TDV 2200: the shared
                // PC key map (spec pc-keymap.json 1.1.0, Ronny 11 December 2026, the same in ndterm
                // and the RetroCore TDV 2200) makes Backspace the DEL key E14, 7F, in the key mapper
                // whether this is on or off; only PC Left sends 08. Measured by
                // TdvBackspaceKeyTests (17 December 2026), with the connection's setting off too.
                // Until 11 December this false made Backspace send BS (08), Ronny's choice of
                // 6 December 2026.
                backspaceSendsDel: false);

        // Component-based handlers

        // Graphics and Tektronix modes



        // Keyboard mapping
        private TDVKeyboardMapper _keyboardMapper;

        public TDV2200Emulator(int width = 80, int height = 24, int maxScrollback = 1000) : base(width, height, maxScrollback)
        {
            // Initialize character sets in base class per TDV spec
            // G0/G1: US ASCII by default (no character mapping, fontNum stays at 0)
            // G2/G3: GraphicsI/II for line drawing when explicitly invoked
            _g0CharacterSet = TDVCharacterSets.TDVCharacterSetType.USASCII;
            _g1CharacterSet = TDVCharacterSets.TDVCharacterSetType.USASCII;
            _g2CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsI;
            _g3CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsII;

            // Initialize component handlers

            // Initialize keyboard mapper
            _keyboardMapper = new TDVKeyboardMapper(CompatibilityHandler.Is2115CompatibilityMode);

            InitialiseGraphics();
        }

        /// <summary>
        /// Builds the graphics planes and switches on the ESC " ground mode.
        ///
        /// A TDV2200 IS the Norsk Data graphic terminal, so this is where the parser is told that
        /// ESC " starts an ND sequence rather than an ordinary escape with '"' as an intermediate.
        /// That switch is per-profile on purpose: on a VT the default reading is the correct one.
        ///
        /// The surface is the ND/Tek addressable space, 1024 x 780, taken from
        /// spec\Tektronix\nd-graphic-terminal-analysis.md. It is deliberately NOT tied to the text
        /// grid: the graphics resolution of these terminals has nothing to do with how many
        /// character cells are on screen, and the renderer scales the composite to fit.
        /// </summary>
        private void InitialiseGraphics()
        {
            var compositor = new Graphics.GraphicsCompositor(NdGraphicsWidth, NdGraphicsHeight);
            var viewport = new Graphics.GraphicsViewport(
                NdGraphicsWidth, NdGraphicsHeight,
                NdGraphicsWidth, NdGraphicsHeight,
                logicalYIncreasesUpward: true,
                preserveAspectRatio: false);

            _graphicsModule = new RetroTerm.Core.Terminal.Graphics.NorskDataGraphicsModule(compositor, viewport);
            _graphicsModule.HardCopyReady += OnBoardHardCopy;
            Graphics = compositor;

            // The two model bytes. 0x40 0x40 is what the spec's own worked example carries, and it
            // is the only concrete pair recorded anywhere in it.
            //
            // WHAT IS NOT KNOWN: which pair means which machine. The spec says these two bytes
            // identify the model - ND-324/Notis, ND-325/Net, ND-246, ND-285, ND-320, ND-322 - and
            // never lists the values. So this answers "an ND graphic terminal" correctly and
            // "which one" only by accident. They are settable so a host that cares can be given
            // the right pair once someone reads them off real hardware.
            _graphicsModule.Gin.NorskDataModelByte1 = 0x40;
            _graphicsModule.Gin.NorskDataModelByte2 = 0x40;

            Parser.NorskDataGraphicsSequences = true;
            Parser.OnNorskDataDispatch += OnNorskDataSequence;
        }

        /// <summary>
        /// Addressable width of the ND graphics space.
        /// </summary>
        internal const int NdGraphicsWidth = 1024;

        /// <summary>
        /// Addressable height of the ND graphics space.
        /// </summary>
        internal const int NdGraphicsHeight = 780;

        private RetroTerm.Core.Terminal.Graphics.NorskDataGraphicsModule? _graphicsModule;

        /// <summary>
        /// Whether the graphics board (the TD720 option of the TDV 2200/9 S) is fitted, so the
        /// terminal answers its identify request. On by default (Ronny, 5 December 2026).
        /// </summary>
        /// <remarks>
        /// NOTIS-BG sends <c>ESC " 17 h</c> at start-up and prints "This terminal has no graphic
        /// option" when nothing answers. Switched off, this terminal behaves like one without the
        /// board, so that path can be tested too.
        /// </remarks>
        public bool GraphicsBoardFitted { get; set; } = true;

        /// <summary>
        /// Time between two ticks of the TD720 board's NMI: 20 ms, a 50 Hz screen tick.
        /// </summary>
        /// <remarks>
        /// ASSUMPTION, NOT MEASURED. The board ROM does not say how often its NMI comes. Its start-up
        /// code (0DF3-0E2D) counts the Z80 cycles in two NMIs only to pick one of three screen
        /// timings, and the board has no crystal of its own (photo, 11 December 2026), so the rate
        /// depends on a clock from outside the board, which no document here shows. Ronny chose a 50 Hz tick on
        /// 11 December 2026 until the crystal is known (BUGS.md B65). With it the text mark and the
        /// cross-hair flip every 20 ticks, 400 ms.
        /// </remarks>
        public int TickIntervalMilliseconds => 20;

        /// <summary>
        /// One NMI tick of the TD720 board, when the board is fitted: it counts the blink timers
        /// and flips the text mark or the cross-hair when they run out.
        /// </summary>
        /// <returns>
        /// True when the mark or the cross-hair was flipped, so the picture changed.
        /// </returns>
        public bool OnPeriodicTick()
        {
            var module = _graphicsModule;
            if (module == null || !GraphicsBoardFitted) return false;

            bool markBefore = module.TextMarkShown;
            bool crossBefore = module.CrosshairShown;
            module.BoardTick();
            return module.TextMarkShown != markBefore || module.CrosshairShown != crossBefore;
        }

        /// <summary>
        /// False: the TDV 2200's text and the TD720 board's graphics are two separate pictures, so
        /// printed text never cuts holes in the graphics.
        /// </summary>
        public override bool TextCutsGraphics => false;


        /// <summary>
        /// The <c>ESC "</c> number that asks the graphics board to identify itself.
        /// </summary>
        /// <remarks>
        /// Read from the TD720 ROM (U61, 067141), in the Ghidra program TDV2200-graphics:
        /// the <c>ESC " n h</c> handler at <c>0421</c> takes n from 1 to 18 and jumps through the
        /// word at <c>0430 + 2n</c>; n = 17 reads <c>0452</c>, which holds <c>04F3</c>.
        /// </remarks>
        internal const int GraphicsBoardIdentifyMode = 17;

        /// <summary>
        /// What the graphics board sends back for <c>ESC " 17 h</c> after a reset: the board's
        /// name, firmware number and version, followed by CR.
        /// </summary>
        /// <remarks>
        /// <para><b>Shorter than the real board's text, on purpose</b></para>
        /// The real ROM text goes on after the version with a copyright line, which is left out here
        /// (Ronny's decision, 6 December 2026). Measured on the D102 machine that day: NOTIS-BG C04
        /// started normally, with graphics, when the reply was only these words and CR. Code that
        /// reads the reply has not been found in NOTIS-BG (BG-UI0 searched in Ghidra), so it is not
        /// known what part of the text it looks at, only that this part is enough.
        /// <para><b>Where the reply comes from</b></para>
        /// Read from the TD720 ROM: routine <c>04F3</c> sends the text at <c>0EFE</c>, then the
        /// byte at <c>F0A7</c> unless it is <c>FF</c>, then the byte at <c>F0A8</c> the same way
        /// (<c>0764</c>-<c>0770</c>). The reset code sets <c>F0A7</c> to <c>0D</c> and
        /// <c>F0A8</c> to <c>FF</c> (<c>00A2</c>-<c>00AB</c>), so after a reset the reply is the
        /// text and one CR. The host can change those two bytes with another <c>ESC "</c>
        /// command; that is not emulated, because its decoding has not been checked.
        /// <para><b>How it reaches the host</b></para>
        /// Every byte leaves the board through routine <c>0C6A</c> (port <c>40h</c> on the board).
        /// The terminal's processor reads it from port <c>80h</c> (U32 <c>96D0</c>-<c>971D</c>):
        /// a byte below <c>80h</c> goes unchanged through <c>00C4</c> to <c>0C3E</c>, which sends
        /// it to the host line. Read in the TDV2200-terminal Ghidra program (BUGS.md B59).
        /// </remarks>
        internal static readonly byte[] GraphicsBoardIdentity =
            System.Text.Encoding.ASCII.GetBytes("TD720 FW067 V1.4\r");

        /// <summary>
        /// The ND graphics protocol handler. Never null on a 2200.
        /// </summary>
        public RetroTerm.Core.Terminal.Graphics.NorskDataGraphicsModule? GraphicsModule => _graphicsModule;

        /// <summary>
        /// Dots per inch, across and down, of the TD720 picture on a printed screen.
        /// </summary>
        /// <remarks>
        /// The same both ways, so the picture keeps the screen's shape (the board's dots are shown
        /// square); 96 puts the 720 dots across 7.5 inches, inside an A4 or Letter page.
        /// </remarks>
        internal const int ScreenPictureDotsPerInch = 96;

        /// <summary>
        /// The TD720 board's picture (Td720Picture), top row first, when any dot is drawn; null
        /// when the picture is empty. Read on the session thread, so it is the picture as the host
        /// last left it.
        /// </summary>
        /// <remarks>
        /// The board keeps y from the BOTTOM (row 0 is the lowest), so screen row r is board y
        /// 335 - r. Every dot is taken as the board holds it; the cross-hair is part of the picture
        /// only when the board has drawn it (it draws it by inverting dots).
        /// </remarks>
        /// <returns>
        /// The picture, or null.
        /// </returns>
        public override RetroTerm.Core.Terminal.Printing.DotPicture? PrintableScreenPicture()
        {
            if (_graphicsModule == null) return null;
            RetroTerm.Core.Terminal.Graphics.Td720Picture picture = _graphicsModule.Picture;
            const int width = RetroTerm.Core.Terminal.Graphics.Td720Picture.Width;
            const int height = RetroTerm.Core.Terminal.Graphics.Td720Picture.Height;
            var dots = new bool[width * height];
            bool any = false;
            for (int row = 0; row < height; row++)
            {
                int y = height - 1 - row;
                int start = row * width;
                for (int x = 0; x < width; x++)
                {
                    if (picture.IsLit(x, y))
                    {
                        dots[start + x] = true;
                        any = true;
                    }
                }
            }

            return any
                ? new RetroTerm.Core.Terminal.Printing.DotPicture(width, height, dots, ScreenPictureDotsPerInch, ScreenPictureDotsPerInch)
                : null;
        }

        /// <inheritdoc/>
        protected override void OnDisplayColoursChanged()
        {
            // One beam, one colour. An amber screen draws amber vectors, which is what the
            // hardware had no choice about.
            var module = _graphicsModule;
            if (module == null) return;

            var (r, g, b) = DisplayForeground;
            module.DrawColour = new Graphics.GraphicsColor(r, g, b);
        }

        /// <summary>
        /// True while an ESC that arrived when the board had the text is held back until the byte
        /// after it shows whether the board acts on it.
        /// </summary>
        private bool _boardEscapeHeld;

        /// <summary>
        /// Handles ESC, and the byte after it, while the graphics board has the text.
        /// </summary>
        /// <param name="b">
        /// The byte from the host.
        /// </param>
        /// <returns>
        /// True when the byte is used up here; false when it goes on to the board's text handling
        /// or to the terminal's parser.
        /// </returns>
        /// <remarks>
        /// <para><b>What the board does</b></para>
        /// Read in the board's ROM: its escape handler (0284) reads the one byte after ESC (0D08).
        /// Of the bytes 20h-7Eh it acts only on 30h-33h (character size, 02F3), 60h-7Ah (line
        /// patterns, 03BC), '/' (02FC), '"' (0357), the apostrophe (158A) and '*' (222E); for every
        /// other one it returns at 02B6, so the ESC and that byte are dropped and the bytes after
        /// them are drawn as text. Measured on RetroCore's emulated TDV 2200 with both real
        /// firmwares from a fresh boot, 6 December 2026: US ESC FF then ESC [ 5 ; 1 0 H Z left the
        /// text screen empty and changed picture bytes about six characters wide.
        /// <para><b>What is not changed</b></para>
        /// An ESC followed by a byte the board acts on, or by a control byte, goes to the terminal's
        /// parser as before, where the existing board handlers take it. The control bytes have
        /// their own board routines (US 0273, GS 026B, FF, SUB, ENQ 07BA, ETB 2737, CR 0662, the
        /// rest 0202); 0202 has not been read.
        /// </remarks>
        private bool TakeBoardEscape(byte b)
        {
            if (!_boardEscapeHeld)
            {
                if (b != 0x1B) return false;
                _boardEscapeHeld = true;
                return true;
            }

            _boardEscapeHeld = false;
            if (b >= 0x20 && b <= 0x7E && !BoardEscapeHandlerTakes(b))
            {
                return true;
            }

            // ESC ' defines a character for the board's fonts 7 to 9 (0284 -> 158A); the board
            // reads the definition itself, so none of it reaches the terminal.
            if (b == 0x27)
            {
                _graphicsModule?.BeginCharacterDefinition();
                return true;
            }

            // The board acts on it: hand the held ESC and this byte to the parser together. Given
            // alone, a lone ESC at the end of a chunk is abandoned by the parser.
            ReadOnlySpan<byte> sequence = stackalloc byte[] { 0x1B, b };
            Parser.ProcessBytes(sequence);
            return true;
        }

        /// <summary>
        /// Whether the board's escape handler (ROM 0284-02B6) acts on a byte 20h-7Eh after ESC.
        /// </summary>
        /// <param name="b">
        /// The byte after ESC.
        /// </param>
        /// <returns>
        /// True for 30h-33h, 60h-7Ah, '/', '"', the apostrophe and '*'.
        /// </returns>
        private static bool BoardEscapeHandlerTakes(byte b)
            => (b >= 0x30 && b <= 0x33) || (b >= 0x60 && b <= 0x7A)
               || b == 0x2F || b == 0x22 || b == 0x27 || b == 0x2A;

        /// <summary>
        /// In 2115 compatible mode the TDV 2200 drops the ESC of every sequence but ESC Q and shows
        /// the byte after it.
        /// </summary>
        /// <remarks>
        /// Main board ROM U93 965090, read 8 December 2026: ESC goes through the control table at
        /// 2473 to 26D2; while 5F22 is clear (ESC Q sets it, 26E1) the next byte that is not Q goes
        /// to 2320, the ordinary byte handler. Ronny decided on 8 December 2026 to follow the ROM
        /// (BUGS.md B48).
        /// </remarks>
        public override bool ShowsSequencesAsTextIn2115Mode => true;

        /// <summary>
        /// ESC ' while the text is the terminal's own: dropped, and what follows is text.
        /// </summary>
        /// <remarks>
        /// Main board ROM U93 965090, read 8 December 2026: control byte 1Bh goes through the table
        /// at 2473 to 26D2; with ESC Q given (5F22 set, 26E1) 26E7 reads ONE byte and dispatches it
        /// at 2718, which knows [, A-L, N, O, P, ^, H and # and returns on anything else. The parser
        /// would take the apostrophe as an intermediate and swallow the next byte as its final, so
        /// the first character of what follows was lost. Nothing reaches the graphics board: only US
        /// (26FA) points the byte handler at the board's forwarder 97A9. While the board has the
        /// text or is drawing, TakeBoardEscape holds the ESC itself and the parser never sees it.
        /// In 2115 mode (5F22 clear) 26D2 shows the byte after ESC as text; see ShowsSequencesAsTextIn2115Mode.
        /// </remarks>
        /// <param name="b">
        /// The byte after ESC.
        /// </param>
        /// <returns>
        /// True when the byte was dropped with its ESC.
        /// </returns>
        internal override bool ConsumeByteAfterEscape(byte b)
        {
            // Every byte 20h-2Fh but # (279A reads the line-size digit after it): ECMA-48 would
            // take it as an intermediate and wait for a final byte; this board takes it as the
            // whole sequence and drops it. Measured too: ESC SP a and ESC ( a show the a (B-esc-20,
            // B-esc-28). Ronny decided on 8 December 2026 to follow the ROM, so ESC ( x, the
            // character set choices and ESC " while the terminal has the text do nothing.
            if (b < 0x20 || b > 0x2F || b == 0x23 || Is2115CompatibilityMode) return false;

            Parser.Reset();
            return true;
        }

        /// <summary>
        /// A TDV2200 is a Tektronix 4014 as well as a text terminal, so bytes go to the vector
        /// decoder first. Most real drawing traffic arrives this way rather than as ESC "
        /// sequences: vectors are what a plotting program sends, and the ND sequences are what it
        /// sends to set things up beforehand.
        /// </summary>
        internal override bool ConsumeGraphicsByte(byte b)
        {
            // The byte after ESC A to ESC L is the character, whatever it is (see
            // HandleEscapeSequence).
            if (_escOPending)
            {
                _escOPending = false;
                WriteEscOCharacter(b);
                return true;
            }

            if (_graphicPageLetter != 0)
            {
                WriteGraphicPageCharacter(_graphicPageLetter, b);
                _graphicPageLetter = 0;
                return true;
            }

            var module = _graphicsModule;
            if (module == null) return false;

            // WHILE THE BOARD'S CROSS-HAIR IS UP every host byte goes to its loop (1C33 -> 1CE1):
            // CR, ESC FF and ESC ENQ end it, everything else is only remembered.
            if (GraphicsBoardFitted && module.BoardCrosshairActive)
            {
                SendCrosshairReply(module, module.TakeCrosshairHostByte(b), 0);
                return true;
            }

            // A byte reaching the board's text loop takes its blinking mark away first (0128 -> 09A5)
            // and starts the count to the next flip again. The byte after an ESC the board holds is
            // read by its escape handler instead, so it does not.
            if (GraphicsBoardFitted) module.BoardByteArrived(_boardEscapeHeld);

            // AFTER A REPLY THE BOARD DROPS BYTES until a control byte (F059; see
            // NorskDataGraphicsModule.SkipTextAfterReply). The board has two readers and they
            // differ:
            //  - its text loop (0131-014B), which runs whenever it is not drawing: 20h-7Eh are
            //    dropped, any byte below 20h or of 7Fh and up clears the flag before it is
            //    looked at, so the GS that starts a drawing ends the skip;
            //  - its byte reader 0D08, used while drawing and inside a character definition: every
            //    byte of 20h and up, 7Fh and up included, and XON and XOFF are skipped without
            //    clearing it (0D17-0D22); any other control byte clears it (0D24).
            // Printable bytes are taken from the terminal only while the board is drawing or has
            // the text; what the text loop's 0F7E does with them otherwise is not read.
            if (GraphicsBoardFitted && module.SkipTextAfterReply)
            {
                if (module.InGraphicsMode || module.DefiningCharacter)
                {
                    if (b >= 0x20) return true;
                    if (b != 0x11 && b != 0x13) module.EndSkipTextAfterReply();
                }
                else if (b < 0x20 || b >= 0x7F)
                {
                    module.EndSkipTextAfterReply();
                }
                else if (module.BoardTakesText)
                {
                    return true;
                }
            }

            // A character definition (ESC ', 158A) takes every byte up to its closing full stop.
            if (GraphicsBoardFitted && module.DefiningCharacter)
            {
                module.TakeDefinitionByte(b);
                return true;
            }

            // The byte after an ESC held while the board had the text belongs to that ESC, before
            // the vector decoder can take it as a coordinate.
            if (_boardEscapeHeld) return TakeBoardEscape(b);

            // In proportional spacing the byte after a drawn character is its advance, whatever
            // it is (board ROM 1108-112A); nothing else may look at it.
            if (GraphicsBoardFitted && module.AwaitingProportionalAdvance)
            {
                module.TakeProportionalAdvance(b);
                return true;
            }

            bool wasDrawing = module.InGraphicsMode;

            if (!module.ConsumeVectorByte(b))
            {
                // FROM A US UNTIL A CAN THE BOARD HAS THE TEXT. It draws each character into its
                // picture with its own font and the text screen gets none of it (board ROM
                // 00FA-0146 and 0257-0262; measured on RetroCore's emulated TDV 2200 with both
                // real firmwares, 6 December 2026). See NorskDataGraphicsModule.BoardTakesText.
                if (GraphicsBoardFitted && module.BoardTakesText && TakeBoardEscape(b))
                {
                    return true;
                }

                // WHILE DRAWING THE BOARD'S ESCAPE HANDLER IS THE SAME ONE: its drawing loop (00E3)
                // sends control bytes through 0202 and 023B to 0284, as the text loop does. So the
                // ESC is held here too, and the byte after it decides: one the board acts on goes
                // to the parser with the ESC as before (line types, ESC " sequences), ESC ' starts
                // a character definition, and any other byte 20h-7Eh is dropped with the ESC.
                if (GraphicsBoardFitted && module.InGraphicsMode && TakeBoardEscape(b))
                {
                    return true;
                }

                if (GraphicsBoardFitted && module.BoardTakesText && module.ConsumeBoardText(b))
                {
                    RequestGraphicsComposite();
                    return true;
                }

                return false;
            }

            // LEAVING GRAPH MODE PUTS THE TEXT CURSOR AT THE LAST PLOTTED POINT.
            //
            // This is how a Tektronix host writes a label anywhere on the screen: move the beam to
            // where the text belongs, drop back to alpha, print. Without it every label lands
            // wherever the previous one happened to end, and a plot's axis numbers come out in a
            // diagonal cascade across the picture instead of beside their tick marks.
            //
            // Found by rendering real gnuplot output and LOOKING at it - the curve, the axes and
            // the border were all correct, and every label was in the wrong place. No assertion in
            // the corpus tests could see it; they check that labels are printed as text, which they
            // were.
            //
            // DERIVED, not quoted: the ND spec does not mention it. It is standard Tek 4010/4014
            // behaviour, and gnuplot's output plainly depends on it.
            //
            // With the TD720 board fitted this does not apply: the text after US goes to the board,
            // which draws it at the last point itself, and the text screen's cursor stays where
            // it was (6 December 2026, see the board text note above).
            if (wasDrawing && !module.InGraphicsMode && !GraphicsBoardFitted)
            {
                PlaceCursorAtLastVector(module);
            }

            // Only repaint when something was actually drawn. A mode switch changes no pixel, and
            // compositing the whole screen for it would cost a frame per byte on a stream that
            // arrives in thousands.
            if (module.InGraphicsMode)
            {
                RequestGraphicsComposite();
            }

            return true;
        }


        /// <summary>
        /// Moves the text cursor to the character cell holding the last drawn point.
        /// </summary>
        private void PlaceCursorAtLastVector(RetroTerm.Core.Terminal.Graphics.NorskDataGraphicsModule module)
        {
            var vectors = module.Vectors;

            // Graphics space is 1024 x 780 regardless of how many character cells are on screen,
            // so the cell is worked out by proportion rather than by any fixed ratio.
            int column = vectors.LastX * Width / NdGraphicsWidth;

            // Y runs UP in the terminal's own space and DOWN the screen, so the row flips.
            int row = (NdGraphicsHeight - 1 - vectors.LastY) * Height / NdGraphicsHeight;

            if (column < 0) column = 0;
            if (column > Width - 1) column = Width - 1;
            if (row < 0) row = 0;
            if (row > Height - 1) row = Height - 1;

            Cursor.Column = column;
            Cursor.Row = row;
        }

        private void OnNorskDataSequence(Parsing.EscapeSequenceParser parser)
        {
            // ESC / ... is the board's other command group (ROM 02FC); nothing of ESC " below
            // applies to it.
            if (parser.NorskDataIntroducer == (byte)'/')
            {
                _graphicsModule?.HandleSlashSequence(parser.Parameters, (char)parser.FinalByte);
                return;
            }

            // ESC " 17 h is the graphics board's identify request. Answered here, before the
            // module sees it, because the reply goes out through this emulator's response path.
            // The module still gets the sequence and does nothing with 17 (BUGS.md B59).
            if (parser.FinalByte == (byte)'h'
                && parser.Parameters.Length > 0
                && parser.Parameters[0] == GraphicsBoardIdentifyMode
                && GraphicsBoardFitted)
            {
                SendResponse(GraphicsBoardIdentity);
                _graphicsModule?.ReplySent();
            }

            // ESC " p1;p2 l sets the two report end bytes (board 03EB: F0A7 = low byte of p1,
            // F0A8 = low byte of p2). The board's parser (04FF) clears all ten numbers to 0 first,
            // so a missing number is 0. Like 17 h above, the module still sees the sequence.
            if (parser.FinalByte == (byte)'l' && parser.Parameters.Length > 0)
            {
                _reportEnd1 = (byte)parser.Parameters[0];
                _reportEnd2 = parser.Parameters.Length > 1 ? (byte)parser.Parameters[1] : (byte)0;
            }

            _graphicsModule?.HandleSequence(parser.Parameters, (char)parser.FinalByte);

            // Flatten immediately, on the pump thread, so the renderer only ever reads a finished
            // picture. Composite double buffers, so this cannot tear what the UI thread is holding.
            Graphics?.Composite();
            OnInvalidated();
        }

        // Note: TDV 2115 C0 control code processing is now handled by TDV2115CompatibilityHandler component
        // Note: Extended control character processing is now handled by TDVInputProcessor component
        // Note: Extended control character handling (SS2/SS3) is now handled by TDVCharacterSetManager component

        /// <summary>
        /// Override HandleCharacter to record the character-generator address (character set and
        /// code) for the TDV2200 ROM font, and the Unicode character that address shows.
        /// The ROM font draws from the address; copy, screen reads and the TrueType font use the
        /// Unicode character (TdvCharacterGenerator).
        /// </summary>
        protected override void HandleCharacter(uint codepoint)
        {
            // In the attribute loop every byte 20h-7Eh is an attribute byte Y, not a character
            // (U93 25C2 -> 25F2); 7Fh is skipped (25FC).
            if (AttributeShiftOut && GraphicRenditionMode == TDVGraphicRenditionMode.Attribute)
            {
                if (codepoint >= 0x20 && codepoint < 0x7F) WriteAttributeMark((byte)codepoint);
                return;
            }

            if (GraphicRenditionMode == TDVGraphicRenditionMode.Attribute)
            {
                WriteCharacterUnderAttributeMarks(codepoint);
                return;
            }

            WriteCharacter(codepoint);
        }

        private void WriteCharacterUnderAttributeMarks(uint codepoint)
        {
            // ATTR. mode: a character takes the attribute of the mark before it, which the main
            // loop has already painted into its cell (U93 2251). If it lands on a mark, that mark
            // is gone and the cells after it are repainted.
            ResolveDeferredWrap();
            ref var before = ref Buffer[Cursor.Row, Cursor.Column];
            bool wasMark = IsAttributeMark(before);
            CharacterAttributes kept = wasMark ? CharacterAttributes.None : before.Attributes;
            int row = Cursor.Row;
            int col = Cursor.Column;
            WriteCharacter(codepoint);
            Buffer[row, col].Attributes = kept;
            if (wasMark) RepaintAttributeMarks();
        }

        // The letter of an ESC A to ESC L waiting for its character byte, 1 to 12; 0 when none.
        private int _graphicPageLetter;

        /// <summary>
        /// The TDV 2200 has the privacy message too (U93 2746 -> 28F5, read 12 December 2026).
        /// </summary>
        /// <remarks>
        /// ESC ^ saves row 25 and the cursor, then a loop of its own writes each byte 20h-7Eh on
        /// row 25 and drops every other byte; ESC \ ends it, and the terminal then waits for keyboard
        /// code FBh (293E, get_keyboard_byte) before it puts the row and the cursor back. That is
        /// the 2215 behaviour TDVPrivacyMessageFeature already carries. Spec cases B-esc-5E and
        /// B-esc-privacy.
        /// </remarks>
        public override bool SupportsPrivacyMessage => true;

        /// <summary>
        /// The TDV 2200 leaves the cursor where it was after CSI L and CSI M.
        /// </summary>
        /// <remarks>
        /// U93 3901 (L) and 3906 (M), reached from the CSI table at 34B0: they read the cursor
        /// (0097), move the lines through DE, and end in 959F, which sets only the attribute state;
        /// nothing moves the cursor. Spec cases B-csi-4C, B-csi-2-4C, B-csi-4D, B-csi-2-4D.
        /// </remarks>
        protected override bool LineEditHomesTheCursor => false;

        /// <summary>
        /// The TDV 2200 writes the privacy message through the cursor (U93 290A, 292D).
        /// </summary>
        public override bool PrivacyMessageMovesTheCursor => true;

        // An ESC O waiting for its character byte.
        private bool _escOPending;

        /// <summary>
        /// Writes the character of an ESC O, as U93 28D1 does.
        /// </summary>
        /// <param name="b">
        /// The host byte after ESC O.
        /// </param>
        /// <remarks>
        /// 20h writes a space; 30h-4Fh writes page 0 code b + 50h (80h-9Fh); 50h-6Fh writes code
        /// b - 50h (00h-1Fh), but only when Graphic Rendition Mode (5F24) is not ATTR.; any other
        /// byte is taken and nothing is written. Spec cases B-esc-4F and B-esc-O-two.
        /// </remarks>
        private void WriteEscOCharacter(byte b)
        {
            if (b == 0x20)
            {
                WriteRomGlyph(0x20);
            }
            else if (b >= 0x30 && b < 0x50)
            {
                WriteRomGlyph(b + 0x50);
            }
            else if (b >= 0x50 && b < 0x70 && GraphicRenditionMode != TDVGraphicRenditionMode.Attribute)
            {
                WriteRomGlyph(b - 0x50);
            }
        }

        /// <summary>
        /// Writes one character of an ESC A to ESC L at the cursor and steps on.
        /// </summary>
        /// <param name="letter">
        /// The escape's letter, 1 for A to 12 for L.
        /// </param>
        /// <param name="b">
        /// The host byte that names the character.
        /// </param>
        /// <remarks>
        /// U93 2A16: code = (b - 20h + offset) AND FFh on page p, then 94C5 writes it with the page
        /// in the attribute's bits 6-7. RetroTerm's TDV 2200 font holds the four 256-glyph pages
        /// of U63 in order, and character sets 0, 2, 3, 4, 5, 6, 7, 1 each reach 128 of them
        /// (FontTDV2200.fontNumOffset), so glyph page x 100h + code is written as the set that
        /// holds it plus a 7-bit code.
        /// </remarks>
        private void WriteGraphicPageCharacter(int letter, byte b)
        {
            int page = ((letter - 1) / 4) + 1;
            int offset = ((letter - 1) % 4) * 0x40;
            int code = (b - 0x20 + offset) & 0xFF;
            WriteRomGlyph((page * 0x100) + code);
        }

        /// <summary>
        /// Writes one glyph of the TDV 2200 character ROM (U63, 0 to 3FFh) at the cursor and steps
        /// on, as 94C5 does.
        /// </summary>
        /// <param name="glyph">
        /// Page x 100h + code.
        /// </param>
        private void WriteRomGlyph(int glyph)
        {
            // 128 glyphs per set: 0, 2, 3, 4, 5, 6, 7, then 1 for 380h-3FFh (FontTDV2200).
            int quarter = glyph / 0x80;
            byte set = quarter == 0 ? (byte)0 : quarter == 7 ? (byte)1 : (byte)(quarter + 1);

            ResolveDeferredWrap();
            int row = Cursor.Row;
            int col = Cursor.Column;
            base.HandleCharacter(' ');
            ref var cell = ref Buffer[row, col];
            TdvCharacterGenerator.Write(ref cell, TdvCharacterRom.Tdv2200, set, (uint)(glyph & 0x7F), CharacterSetVariant);
        }

        /// <summary>
        /// Writes the invisible attribute mark for attribute byte Y at the cursor and steps on.
        /// </summary>
        /// <param name="y">
        /// The 7-bit attribute byte, 20h to 7Eh.
        /// </param>
        /// <remarks>
        /// U93 25F2, so_byte_to_attribute_mark: Y 20h-2Fh low intensity (V 2), 30h-3Fh blink (8),
        /// 40h-4Fh inverse (1), 50h-5Fh underline (4), 60h-6Fh invisible (0Fh), 70h-7Eh normal (0).
        /// The cell holds code V OR 10h with attribute 0Fh (invisible), then
        /// margin_bell_and_advance_cursor (94C8). The main loop (2251) then gives every cell up
        /// to the next mark the attribute V.
        /// </remarks>
        internal void WriteAttributeMark(byte y)
        {
            int v;
            if (y < 0x30) v = 0x02;
            else if (y < 0x40) v = 0x08;
            else if (y < 0x50) v = 0x01;
            else if (y < 0x60) v = 0x04;
            else if (y < 0x70) v = 0x0F;
            else v = 0x00;

            ResolveDeferredWrap();
            int row = Cursor.Row;
            int col = Cursor.Column;

            // A space takes the position and steps the cursor exactly as a character does; the
            // cell is then made the mark.
            base.HandleCharacter(' ');
            ref var cell = ref Buffer[row, col];
            cell.Codepoint = (uint)(v | 0x10);
            cell.CharacterSet = 0;
            cell.FontNumber = 0;
            cell.Attributes = CharacterAttributes.Hidden;
            RepaintAttributeMarks();

            // A mark goes through margin_bell_and_advance_cursor (94C8) like a character.
            CheckMarginBell(row, col);
        }

        /// <summary>
        /// True while SO has started the attribute loop in Graphic Rendition Mode ATTR.
        /// </summary>
        internal bool AttributeShiftOut { get; private set; }

        private static bool IsAttributeMark(in TerminalCell cell) =>
            (cell.Attributes & CharacterAttributes.Hidden) != 0 && cell.Codepoint >= 0x10 && cell.Codepoint < 0x20;

        private static CharacterAttributes AttributesOf(int v)
        {
            if (v == 0x0F) return CharacterAttributes.Hidden;
            CharacterAttributes a = CharacterAttributes.None;
            if ((v & 1) != 0) a |= CharacterAttributes.Reverse;
            if ((v & 2) != 0) a |= CharacterAttributes.Dim;
            if ((v & 4) != 0) a |= CharacterAttributes.Underline;
            if ((v & 8) != 0) a |= CharacterAttributes.Blink;
            return a;
        }

        /// <summary>
        /// Gives every cell the attribute of the last mark before it, as the main loop does
        /// (U93 2251-2297): it walks the screen, a cell with code 10h-1Fh and no page bits is a
        /// mark and sets V to its low four bits, any other cell is given V.
        /// </summary>
        private void RepaintAttributeMarks()
        {
            CharacterAttributes current = CharacterAttributes.None;
            bool any = false;
            for (int r = 0; r < Height; r++)
            {
                for (int c = 0; c < Width; c++)
                {
                    ref var cell = ref Buffer[r, c];
                    if (IsAttributeMark(cell))
                    {
                        current = AttributesOf((int)(cell.Codepoint & 0x0F));
                        any = true;
                        continue;
                    }

                    if (any) cell.Attributes = current;
                }
            }

            OnInvalidated();
        }

        private void WriteCharacter(uint codepoint)
        {
            // Perform a wrap the previous character deferred FIRST, so the position read below
            // is the one the base really writes to. Without this a character that wrapped got
            // its font number on the last column of the line above. The base's own call is then
            // a no-op.
            ResolveDeferredWrap();

            // Store current cursor position before base call (this is where the character will be written)
            int row = Cursor.Row;
            int col = Cursor.Column;

            // Determine fontNum based on SS2/SS3 or locking shift state
            byte fontNum = CharacterSetManager.NextFontNumber;

            if (fontNum == 0)
            {
                var activeSet = GetActiveCharacterSetType();
                if (activeSet == TDVCharacterSets.TDVCharacterSetType.GraphicsI)
                {
                    fontNum = 2;
                }
                else if (activeSet == TDVCharacterSets.TDVCharacterSetType.GraphicsII)
                {
                    fontNum = 3;
                }
            }

            // The 16 national positions (# $ % & ' @ [ \ ] ^ _ ` { | } ~) of character set 1 are
            // stored as the firmware stores them: the code its national table gives for the
            // nationality in force, on character-generator page 1, which is RetroTerm's set 3
            // (U93 2320 -> U32 94AB -> 2B2C; Tdv2200NationalCharacters). Only set 1 is looked up
            // here: what the firmware does with a national position while another set is shifted
            // in is not read yet (docs\BUGS.md B61).
            if (fontNum == 0 && codepoint < 0x80
                && Tdv2200NationalCharacters.TryMap((byte)codepoint, _nationalColumn, out byte pageOneCode))
            {
                fontNum = 3;
                codepoint = pageOneCode;
            }

            // The base writes the code as it came; the cell is completed below.
            base.HandleCharacter(codepoint);

            // Set FontNumber for the character we just wrote
            // The cell keeps the character-generator address (set and code) for the ROM font and
            // the Unicode character that address shows for everything that reads the screen as
            // text. See TdvCharacterGenerator.
            ref var cell = ref Buffer[row, col];
            TdvCharacterGenerator.Write(ref cell, TdvCharacterRom.Tdv2200, fontNum, codepoint, CharacterSetVariant);

            // Clear SS2/SS3 flags after use
            if (CharacterSetManager.IsSS2Active || CharacterSetManager.IsSS3Active)
            {
                CharacterSetManager.ClearSingleShiftFlags();
            }

            // The margin bell, after every character written (U32 94C8 -> 9542; measured
            // 23 December 2026, Tdv2200MarginBellTests in RetroCore).
            CheckMarginBell(row, col);
        }

        #region Overrides

        /// <summary>
        /// TDV 2200 has scrollback
        /// </summary>
        public override int MaxScrollback => 10000;

        /// <summary>
        /// Exposes the keyboard indicator lamps driven by ENQ/ACK/NAK/SYN so the virtual
        /// keyboard can mirror them.
        /// </summary>

        /// <summary>
        /// SGR as the TDV 2200/9 S firmware does it (csi_m, U93 3B3A).
        /// </summary>
        /// <param name="parameters">
        /// The SGR parameters, as parsed.
        /// </param>
        /// <remarks>
        /// The firmware starts from 0 and ORs in one value per parameter from its table at 3BA1:
        /// 0 gives 0, 2 low intensity (2), 4 underline (4), 5 blink (8), 7 inverse (1). Any other
        /// parameter is skipped (bold, italic, rapid blink, strike-through, colours). So 0 resets
        /// only when it stands alone, and "5;0" is blink. 8 makes the result invisible (0Fh) at
        /// once (3B7C). A result of 0Eh or 0Fh from the table is thrown away (3B63-3B6A), so the
        /// attribute in force is unchanged. Parameter 50 goes to its own routine (3B81) and is left
        /// to the base handling here, as before.
        /// </remarks>
        protected override void HandleSgr(ReadOnlySpan<int> parameters)
        {
            if (GraphicRenditionMode != TDVGraphicRenditionMode.Sgr)
            {
                return;
            }

            int v = 0;
            for (int i = 0; i < parameters.Length; i++)
            {
                int p = parameters[i];
                if (p == 50)
                {
                    base.HandleSgr(parameters);
                    return;
                }

                if (p == 8)
                {
                    v = 0x0F;
                    break;
                }

                if (p == 2) v |= 0x02;
                else if (p == 4) v |= 0x04;
                else if (p == 5) v |= 0x08;
                else if (p == 7) v |= 0x01;
            }

            if (v == 0x0F && !ContainsEight(parameters)) return;
            if (v == 0x0E) return;

            CurrentAttributes = (CurrentAttributes & ~SgrBits) | AttributesOf(v);
        }

        private const CharacterAttributes SgrBits = CharacterAttributes.Reverse | CharacterAttributes.Dim
            | CharacterAttributes.Underline | CharacterAttributes.Blink | CharacterAttributes.Hidden
            | CharacterAttributes.Bold | CharacterAttributes.Italic | CharacterAttributes.RapidBlink
            | CharacterAttributes.Strikethrough;

        private static bool ContainsEight(ReadOnlySpan<int> parameters)
        {
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i] == 8) return true;
            }

            return false;
        }

        /// <summary>
        /// The TDV 2200 obeys SGR only in Graphic Rendition Mode SGR: csi_m (U93 3B3A) reads
        /// 5F24 and, unless it is 2, ends the sequence at 28B5 without acting on it.
        /// </summary>
        public override bool ObeysSgrOnlyInSgrPosition => true;

        /// <summary>
        /// A change of the Graphic Rendition Mode switch (mode 62) erases the screen and homes the
        /// cursor on the TDV 2200 as well.
        /// </summary>
        /// <remarks>
        /// Measured on the real TDV 2200/9 S firmware, 23 December 2026
        /// (docs\spec\TDV1200\ROM\measured-open-cases-2026-12-23.txt, case 4, state B): HELLO,
        /// then CSI 62 l (5F24 02 to 00): no row has ink, the cursor is at row 1 col 1, and the
        /// next character is drawn there. Only the change from SGR to ATTR. was measured; the
        /// base compares the switch before and after the whole list, as the TDV 2215 firmware
        /// does. In state A ESC [ is no sequence, so CSI 62 h is drawn as text (same case).
        /// </remarks>
        protected override bool ErasesTheScreenWhenGraphicRenditionModeChanges => true;

        /// <summary>
        /// CSI n X on the TDV 2200: erases n cells from the cursor, running over the end of a row
        /// into the next one, and stops after the last cell of the screen.
        /// </summary>
        /// <param name="row">
        /// The cursor row.
        /// </param>
        /// <param name="col">
        /// The cursor column.
        /// </param>
        /// <param name="count">
        /// How many cells to erase.
        /// </param>
        /// <remarks>
        /// Measured on the real TDV 2200/9 S firmware, 22 December 2026
        /// (docs\spec\TDV1200\ROM\measured-cr-lf-so-csi-x-2026-12-22.txt, Q3, state B): CSI 24;70 H
        /// CSI 100 X erased row 24 from column 70 and all of row 25, and left row 1 alone; CSI
        /// 25;70 H CSI 20 X erased row 25 from column 70 only. The cursor stays, nothing is sent,
        /// and the erased cells read 00/00. The base stops at the end of the cursor's row.
        /// </remarks>
        protected override void EraseCharacters(int row, int col, int count)
        {
            int r = row;
            int c = col;
            for (int i = 0; i < count && r < Height; i++)
            {
                Buffer[r, c] = TerminalCell.Empty;
                c++;
                if (c >= Width)
                {
                    c = 0;
                    r++;
                }
            }
        }

        /// <summary>
        /// The TDV 2200's LF moves down one row and keeps the column whatever the Carriage Return
        /// set-up says.
        /// </summary>
        /// <remarks>
        /// Measured on the real TDV 2200/9 S firmware, 22 December 2026
        /// (docs\spec\TDV1200\ROM\measured-cr-lf-so-csi-x-2026-12-22.txt, Q1 d, set-ups A CR and
        /// A CRLF): "after 0A: cursor row 2 col 4" in both.
        /// </remarks>
        protected override bool LineFeedReturnsInNewLineMode => false;

        /// <summary>
        /// Override HandleExecute to intercept SI/SO control codes and properly manage
        /// character set invocation. SI (0x0F) and SO (0x0E) need to update _invokedCharacterSet
        /// to ensure correct FontNumber is used after LS2/LS3 locking shifts.
        /// </summary>
        protected override void HandleExecute(byte control)
        {
            // Any other control ends the attribute loop and runs as that control (U93 25D3 ->
            // 232D). SO and SI are handled below; ESC never arrives here while the loop is on
            // (TDVInputProcessor drops it, 25CE).
            if (control != 0x0E && control != 0x0F) AttributeShiftOut = false;

            switch (control)
            {
                case 0x0D: // CR
                case 0x0A: // LF
                    // Measured on the real TDV 2200/9 S firmware, 22 December 2026
                    // (docs\spec\TDV1200\ROM\measured-cr-lf-so-csi-x-2026-12-22.txt, Q1 d):
                    // in state B a CR or LF right after ESC [ does nothing at all and ends the
                    // sequence, so the bytes after it are drawn as text ("41 42 1B 5B 0D 31 6D
                    // 41" shows A B 1 m A, the cursor never leaving column 3 for the CR). The
                    // same after a parameter, measured 23 December 2026
                    // (docs\spec\TDV1200\ROM\measured-open-cases-2026-12-23.txt, cases 1.0 to
                    // 1.5): "41 42 1B 5B 31 0D 6D 41", the same with 0A, and "1B 5B 31 3B 0D"
                    // leave the cursor at column 3 and draw "m A" as text, in the CR and the
                    // CRLF set-up alike. After an intermediate byte it was not measured, so
                    // there it still goes the ordinary way. In state A ESC [ is no sequence at
                    // all (ConsumeByteAfterEscape is not reached; the 2115 handling shows the
                    // '['), so this cannot arise there.
                    if ((Parser.State == Parsing.ParserState.CsiEntry || Parser.State == Parsing.ParserState.CsiParam)
                        && !Is2115CompatibilityMode)
                    {
                        Parser.Reset();
                        return;
                    }

                    if (control == 0x0D && NewLineMode && !TektronixMode)
                    {
                        // The same measurement, Q1 b and c: with the Carriage Return set-up at
                        // CRLF (CSI 32 h, NewLineMode here) a received CR goes to column 1 of
                        // the NEXT row; at CR (CSI 32 l) to column 1 of the same row, which is
                        // the base's CR. States A and B alike, and an echoed RETURN (Q1 e) the
                        // same way. What CR does on row 25 with CRLF was not measured; it takes
                        // the line feed's path (HandleLineFeed), as a received LF there does.
                        // Printer Mode LOG: CR with CRLF jumps to the LF routine (U93 25A8 -> 257F),
                        // which prints the cursor's row first (9587).
                        LogRow();
                        base.HandleExecute(control);
                        HandleLineFeed();
                        return;
                    }

                    // Printer Mode LOG: the LF routine (U93 257F) prints the cursor's row first
                    // (U32 9587). A plain CR does not.
                    if (control == 0x0A && !TektronixMode) LogRow();

                    // A received LF keeps the column whatever the set-up says: see
                    // LineFeedReturnsInNewLineMode.
                    break;

                case 0x0E: // SO - Shift Out to G1
                    // Graphic Rendition Mode ATTR. (5F24 = 0, state A): SO starts the attribute
                    // loop (U93 25AB -> 25C2) instead of a character-set shift.
                    if (GraphicRenditionMode == TDVGraphicRenditionMode.Attribute)
                    {
                        AttributeShiftOut = true;
                        return;
                    }

                    InvokeCharacterSet(1);
                    return;
                case 0x0F: // SI - Shift In to G0
                    if (GraphicRenditionMode == TDVGraphicRenditionMode.Attribute)
                    {
                        AttributeShiftOut = false;
                        return;
                    }

                    InvokeCharacterSet(0);
                    return;

                case 0x05: // ENQ
                    // ESC ENQ is the standard Tektronix identification request; a BARE ENQ is
                    // something else entirely and must not be answered with a screen report.
                    //
                    // Telling them apart is only possible because a C0 arriving inside an escape
                    // sequence now executes WITHOUT abandoning the sequence, so the parser is still
                    // in the Escape state here. Before that, these two were the same byte with no
                    // context, and this reply could not have been written at all.
                    if (Parser.State == Parsing.ParserState.Escape)
                    {
                        SendIdentificationReply();
                        return;
                    }
                    break;

                case 0x17: // ETB
                    // ESC ETB is the TD720 board's hard copy of the whole picture (2737: rows 335
                    // down to 0 through 2749). Only while the board reads the bytes: after US or GS.
                    if (Parser.State == Parsing.ParserState.Escape && GraphicsBoardFitted && _graphicsModule != null
                        && (_graphicsModule.BoardTakesText || _graphicsModule.InGraphicsMode))
                    {
                        _graphicsModule.MakeHardCopy(RetroTerm.Core.Terminal.Graphics.Td720Picture.Height - 1, 0);
                        return;
                    }

                    break;

                case 0x1A: // SUB
                    // ESC SUB is the TD720 board's cross-hair (02C5 -> 02E4): with F0A9 = 0 the
                    // keyboard cross-hair 1BF7, with F0A9 = 1 (ESC " 1 q) the light pen 1EB1
                    // (BUGS.md B69). Only while the board reads the bytes: after US or GS.
                    if (Parser.State == Parsing.ParserState.Escape && GraphicsBoardFitted && _graphicsModule != null
                        && (_graphicsModule.BoardTakesText || _graphicsModule.InGraphicsMode))
                    {
                        if (_graphicsModule.LightPenSelected)
                        {
                            _graphicsModule.StartLightPen();
                            return;
                        }

                        _graphicsModule.StartBoardCrosshair();
                        Graphics?.Composite();
                        OnInvalidated();
                        return;
                    }

                    break;

                case 0x0C: // FF
                    // ESC FF is the TD720 board's erase (board ROM 02DB, read in Ghidra: it sends
                    // 84h to the main board, then 07A6 erases the picture through 0A5E, then 0273 =
                    // alpha mode, as US does). NOTIS-BG sends US ESC FF CAN before and after every
                    // chart. The rest of 07A6 (07E8, 061F, F07A, F099/F09A) is not modelled.
                    if (Parser.State == Parsing.ParserState.Escape && GraphicsBoardFitted && _graphicsModule != null)
                    {
                        _graphicsModule.ErasePicture();

                        // The 84h the board sends also ERASES THE TEXT SCREEN. The main board's
                        // routine for board code 84h (U32 9754, read and run with both real
                        // firmwares by the RetroCore session, 5 December 2026) homes the cursor
                        // (124B, HL=0101) and erases to row 25, column 80 with spaces (153E). So
                        // NOTIS-BG's form is gone while its chart is up, and text and graphics are
                        // shown overlaid (Ronny's decision, 5 December 2026).
                        ErasePage();
                        CursorHome();
                        Graphics?.Composite();
                        OnInvalidated();
                        return;
                    }

                    // A bare FF ROLLS THE SCREEN UP ONE ROW and the cursor stays (U93 259A ->
                    // 955B: Step roll clear_row1_then_scroll_up, Smooth roll the same in steps),
                    // whatever the cursor row and whatever Roll/Page says. Measured by the shared
                    // spec (B-c0-top-0C, B-c0-mid-0C); the base's FF is a line feed.
                    if (Parser.State != Parsing.ParserState.Escape)
                    {
                        LogRow();   // Printer Mode LOG: 259A calls 9587 before the roll
                        ScrollUp();
                        return;
                    }

                    break;
            }
            base.HandleExecute(control);
        }
        /// <summary>
        /// Answers <c>ESC ENQ</c> the way the TD720 graphics board does: a status byte, the
        /// current drawing position as four bytes, then the two report end bytes.
        /// </summary>
        /// <remarks>
        /// Read from the board's ROM (Ghidra program TDV2200-graphics), Ronny's choice of
        /// 5 December 2026 to do what the ROM does:
        ///  - <c>07BA</c> calls <c>07CB</c> for the status byte: <c>31h</c>, plus 2 when a left
        ///    margin is set, plus 4 in text (alpha) mode.
        ///  - <c>0741</c>/<c>0775</c> send x, then y, each as (bits 5-9) + 20h then (bits 0-4) + 20h,
        ///    after scaling the position from dots back to Tektronix units.
        ///  - <c>0764</c> sends the byte at <c>F0A7</c>, then the one at <c>F0A8</c>, each unless it
        ///    is <c>FF</c>. Reset sets CR and none; <c>ESC " p1;p2 l</c> sets them.
        /// <para><b>Replaced</b></para>
        /// Until 5 December 2026 this sent five bytes plus two fixed "model bytes" 40h 40h, read
        /// from the GRAPHIC-TERM analysis. On the board those two are the end bytes, and that
        /// program sets them to CR LF with <c>ESC "13;10l</c> before it asks (BUGS.md B59).
        /// <para><b>Not modelled</b></para>
        /// The board's scaling-off switch (<c>ESC " 5;1 h</c>) is honoured only as far as
        /// CoordinatesAreDots goes. The margin bit comes from the board text's margin (F07A).
        /// </remarks>
        private void SendIdentificationReply()
        {
            var module = _graphicsModule;
            if (module == null || !GraphicsBoardFitted) return;

            // The board has ONE point, F014/F016 in dots: every vector point sets it and its text
            // moves it on (07BA sends F014/F016 after 07CB). So the reply after text includes the
            // text's advance; measured on RetroCore's emulated TDV 2200 with both real firmwares,
            // 6 December 2026: GS (0,384) US "ABC" ESC ENQ answered x 38, y 384 (dots 27, 165).
            // It scales back on the way out, rounding, so the reply is the round trip, not the
            // Tektronix value that was sent. Until 6 December 2026 this reported the last vector
            // point and ignored the text.
            (int dotX, int dotY) = module.TextPosition;
            int x = ScaleRounded(dotX, TekMaxX, BoardMaxDotX);
            int y = ScaleRounded(dotY, TekMaxY, BoardMaxDotY);

            // With the do-not-scale flag set (ESC "5;1h) the board sends its dots unscaled: 0741
            // and 0752 test F09F and jump past the scale-back calls (read in Ghidra). The point is
            // then held as the dots that arrived.
            if (module.CoordinatesAreDots)
            {
                x = dotX;
                y = dotY;
            }

            Span<byte> reply = stackalloc byte[7];
            int n = 0;
            byte status = 0x31;

            // 07CD: plus 2 when the margin F07A is not 0 (the board's text margin, 360 after its
            // text wrapped below the bottom); 07D6: plus 4 when F072 is 3.
            if (module.TextMargin != 0) status |= 0x02;
            if (!module.InGraphicsMode) status |= 0x04;
            reply[n++] = status;
            reply[n++] = (byte)(((x >> 5) & 0x1F) + 0x20);
            reply[n++] = (byte)((x & 0x1F) + 0x20);
            reply[n++] = (byte)(((y >> 5) & 0x1F) + 0x20);
            reply[n++] = (byte)((y & 0x1F) + 0x20);
            if (_reportEnd1 != 0xFF) reply[n++] = _reportEnd1;
            if (_reportEnd2 != 0xFF) reply[n++] = _reportEnd2;

            SendResponse(reply.Slice(0, n));
            module.ReplySent();
        }

        /// <summary>
        /// True while the TD720 board's cross-hair has the keyboard: every key goes to
        /// <see cref="TakeGraphicsBoardKey"/> as its keyboard code and nothing goes to the host.
        /// </summary>
        /// <remarks>
        /// The board sends 81h to the main board when its cross-hair starts (0D34) and 80h when it
        /// ends (0D39). On 81h the main board's firmware points its keyboard hook (5804) at 9794,
        /// which sends 81h and the key's own keyboard code to the board instead of handling the key;
        /// 80h puts the hook back to 2370 (main board U32 9720-9745, read 7 December 2026).
        /// </remarks>
        public bool GraphicsBoardHasKeyboard => GraphicsBoardFitted && _graphicsModule != null && _graphicsModule.BoardCrosshairActive;

        /// <summary>
        /// Whether a key press is CLEAR: the 4580 keyboard sends code FBh for it (Ctrl+F4, F54).
        /// </summary>
        /// <param name="gridPosition">
        /// The TDV key's grid position.
        /// </param>
        /// <param name="shift">
        /// True when Shift is held.
        /// </param>
        /// <param name="ctrl">
        /// True when Ctrl is held.
        /// </param>
        /// <returns>
        /// True when the keyboard sends FBh for this press.
        /// </returns>
        public static bool IsClearKey(string gridPosition, bool shift, bool ctrl)
        {
            if (!Tdv4580Keyboard.HasKey(gridPosition)) return false;
            Tdv4580Modifiers modifiers = ctrl
                ? (shift ? Tdv4580Modifiers.CtrlShift : Tdv4580Modifiers.Ctrl)
                : (shift ? Tdv4580Modifiers.Shift : Tdv4580Modifiers.Plain);
            return Tdv4580Keyboard.KeyboardCode(gridPosition, modifiers) == 0xFB;
        }

        /// <summary>
        /// The keyboard sent FBh, CLEAR (Ctrl with F54 on the 4580): removes a privacy message
        /// if one is up; otherwise clears keyboard lamps 1 to 3 when the Clear Lamps setting is
        /// Both or Key.
        /// </summary>
        /// <returns>
        /// True when a privacy message was removed.
        /// </returns>
        /// <remarks>
        /// The privacy message half is U93 293E, which waits for exactly FBh after ESC \. The
        /// lamp half was measured on the real TDV 2200/9 S firmware, 23 December 2026
        /// (docs\spec\TDV1200\ROM\measured-open-cases-2026-12-23.txt, case 5, state B): after
        /// CSI 1;2;3;4 S, keyboard byte FB sent nothing to the host and took the lamp byte 5855
        /// from 0F to 08 with Clear Lamps (5F20) at Both or Key, and left it at 0F with Syn. Lamp 4
        /// is never cleared. The plain and shifted F54 (9B, BF) sent ESC [ 58 _ and ESC [ 59 _ and
        /// cleared nothing. What FBh does to the lamps while a privacy message is up was not
        /// measured, so then only the message is removed. The separate ENQ, ACK and NAK lamps
        /// (KeyboardLights, the 2115 lamps) are left alone: the measurement did not light them.
        /// </remarks>
        public bool PressClearKeyCode()
        {
            if (PrivacyMessage.IsActive) return PressClearKey();

            if (ClearKeyClearsLamps) TDV2115CompatibilityHandler.ClearMessageLampsOneToThree(this);

            return false;
        }

        /// <summary>
        /// One key for the board's cross-hair, as the 4580 keyboard's own code (Tdv4580Keyboard.KeyboardCode).
        /// </summary>
        /// <param name="code">
        /// The key's keyboard code.
        /// </param>
        public void TakeGraphicsBoardKey(byte code)
        {
            var module = _graphicsModule;
            if (module == null || !GraphicsBoardHasKeyboard) return;
            SendCrosshairReply(module, module.TakeCrosshairKey(code), code);
        }

        /// <summary>
        /// THE one place a key surface hands a TDV key to the graphics board while the board holds
        /// the keyboard: the key's 4580 keyboard code goes to the board and nothing goes to the host.
        /// </summary>
        /// <remarks>
        /// A key the keyboard sends no code for with these modifiers (a code below 0) reaches neither
        /// the main board nor the graphics board, so it is taken and does nothing.
        /// </remarks>
        /// <param name="gridPosition">
        /// The TDV key's grid position.
        /// </param>
        /// <param name="shift">
        /// True when Shift is held.
        /// </param>
        /// <param name="ctrl">
        /// True when Ctrl is held.
        /// </param>
        /// <returns>
        /// True when the board took the key, so the surface must send nothing; false when the board
        /// does not hold the keyboard.
        /// </returns>
        public bool TryTakeGraphicsBoardKey(string gridPosition, bool shift, bool ctrl)
        {
            if (!GraphicsBoardHasKeyboard) return false;
            if (!Tdv4580Keyboard.HasKey(gridPosition)) return true;

            Tdv4580Modifiers modifiers = ctrl
                ? (shift ? Tdv4580Modifiers.CtrlShift : Tdv4580Modifiers.Ctrl)
                : (shift ? Tdv4580Modifiers.Shift : Tdv4580Modifiers.Plain);
            int code = Tdv4580Keyboard.KeyboardCode(gridPosition, modifiers);
            if (code >= 0) TakeGraphicsBoardKey((byte)code);
            return true;
        }

        /// <summary>
        /// The board's hard copy goes to the terminal's printer, as one print job.
        /// </summary>
        /// <remarks>
        /// On the terminal the board hands every byte to the main board as 83h and the byte, and the
        /// main board writes it through port 18h rather than the host line (main board U32 9751,
        /// U93 0D4E). The bytes are the board's own: Epson-style ESC A, ESC K bit-image lines
        /// (Td720HardCopy). RetroTerm's print collector reads text lines, so it does not draw them
        /// as a picture yet (BUGS.md B66).
        /// </remarks>
        private void OnBoardHardCopy(List<byte> bytes)
        {
            var sink = PrintSink;
            if (sink == null) return;

            byte[] array = bytes.ToArray();
            sink.Write(array);
            sink.EndJob();
        }

        /// <summary>
        /// True while the board waits for a light pen hit; a mouse click on the picture is the hit.
        /// </summary>
        public override bool TektronixGinActive => GraphicsBoardFitted && _graphicsModule != null && _graphicsModule.LightPenWaiting;

        /// <summary>
        /// The light pen does not take the keyboard: keys still go to the host (no 81h, 1EB1).
        /// </summary>
        public override bool TektronixGinKeysEndPick => false;

        /// <summary>
        /// Where the mouse is over the picture, kept for the hit.
        /// </summary>
        /// <param name="surfaceX">
        /// Column on the graphics surface.
        /// </param>
        /// <param name="surfaceY">
        /// Row on the graphics surface.
        /// </param>
        public override void MoveTektronixCrosshair(int surfaceX, int surfaceY)
        {
            _penSurfaceX = surfaceX;
            _penSurfaceY = surfaceY;
        }

        /// <summary>
        /// A light pen hit at the last mouse position (1EF6-1F19): '@' (F324, always 40h), the dot as
        /// x then y through 0741 (Tektronix units unless ESC " 5 ; 1 h), the end bytes (0764), then the
        /// text point back and alpha mode; the host bytes held while waiting are then read.
        /// </summary>
        /// <param name="key">
        /// Ignored: the pen report always starts with '@'.
        /// </param>
        /// <returns>
        /// False when no hit was awaited.
        /// </returns>
        public override bool SendTektronixGinPick(byte key)
        {
            var module = _graphicsModule;
            if (!TektronixGinActive || module == null) return false;

            (int x, int y) = module.SurfaceToDot(_penSurfaceX, _penSurfaceY);
            if (!module.CoordinatesAreDots)
            {
                x = ScaleRounded(x, TekMaxX, BoardMaxDotX);
                y = ScaleRounded(y, TekMaxY, BoardMaxDotY);
            }

            Span<byte> reply = stackalloc byte[7];
            int n = 0;
            reply[n++] = 0x40;
            reply[n++] = (byte)(((x >> 5) & 0x1F) + 0x20);
            reply[n++] = (byte)((x & 0x1F) + 0x20);
            reply[n++] = (byte)(((y >> 5) & 0x1F) + 0x20);
            reply[n++] = (byte)((y & 0x1F) + 0x20);
            if (_reportEnd1 != 0xFF) reply[n++] = _reportEnd1;
            if (_reportEnd2 != 0xFF) reply[n++] = _reportEnd2;
            SendResponse(reply.Slice(0, n));
            module.EndLightPen();

            // The board's loop 1F1C read no host bytes while it waited; they are read now, in order.
            if (_penHeld.Count > 0)
            {
                byte[] held = _penHeld.ToArray();
                _penHeld.Clear();
                ProcessData(held);
            }

            Graphics?.Composite();
            OnInvalidated();
            return true;
        }

        /// <summary>
        /// Keeps host bytes that arrive while the board waits for a light pen hit; they are read
        /// after the hit (board loop 1F1C reads none).
        /// </summary>
        /// <param name="data">
        /// The bytes not yet read.
        /// </param>
        internal override void HoldWhileLightPenWaits(ReadOnlySpan<byte> data)
        {
            for (int i = 0; i < data.Length; i++) _penHeld.Add(data[i]);
        }

        private readonly System.Collections.Generic.List<byte> _penHeld = new();
        private int _penSurfaceX;
        private int _penSurfaceY;

        /// <summary>
        /// Sends what the board sends when its cross-hair ends, and repaints.
        /// </summary>
        /// <remarks>
        /// A pick key goes first (0C6A at 1C88), then the position F035/F037 as x then y, each two
        /// bytes (0741/0775: bits 5-9 plus 20h, bits 0-4 plus 20h), scaled back to Tektronix units
        /// unless ESC " 5 ; 1 h is in force, then the end bytes F0A7/F0A8 (0764). Host ESC FF sends
        /// the end bytes alone (1D05). Host CR sends nothing.
        /// </remarks>
        private void SendCrosshairReply(RetroTerm.Core.Terminal.Graphics.NorskDataGraphicsModule module,
            RetroTerm.Core.Terminal.Graphics.NorskDataGraphicsModule.CrosshairOutcome outcome, byte key)
        {
            Span<byte> reply = stackalloc byte[7];
            int n = 0;
            switch (outcome)
            {
                case RetroTerm.Core.Terminal.Graphics.NorskDataGraphicsModule.CrosshairOutcome.EndedWithKey:
                    reply[n++] = key;
                    n = AppendCrosshairPosition(module, reply, n);
                    break;
                case RetroTerm.Core.Terminal.Graphics.NorskDataGraphicsModule.CrosshairOutcome.EndedWithPosition:
                    n = AppendCrosshairPosition(module, reply, n);
                    break;
                case RetroTerm.Core.Terminal.Graphics.NorskDataGraphicsModule.CrosshairOutcome.EndedWithEndBytes:
                    if (_reportEnd1 != 0xFF) reply[n++] = _reportEnd1;
                    if (_reportEnd2 != 0xFF) reply[n++] = _reportEnd2;
                    break;
            }

            if (n > 0) SendResponse(reply.Slice(0, n));
            Graphics?.Composite();
            OnInvalidated();
        }

        private int AppendCrosshairPosition(RetroTerm.Core.Terminal.Graphics.NorskDataGraphicsModule module, Span<byte> reply, int n)
        {
            (int x, int y) = module.CrosshairPosition;
            if (!module.CoordinatesAreDots)
            {
                x = ScaleRounded(x, TekMaxX, BoardMaxDotX);
                y = ScaleRounded(y, TekMaxY, BoardMaxDotY);
            }

            reply[n++] = (byte)(((x >> 5) & 0x1F) + 0x20);
            reply[n++] = (byte)((x & 0x1F) + 0x20);
            reply[n++] = (byte)(((y >> 5) & 0x1F) + 0x20);
            reply[n++] = (byte)((y & 0x1F) + 0x20);
            if (_reportEnd1 != 0xFF) reply[n++] = _reportEnd1;
            if (_reportEnd2 != 0xFF) reply[n++] = _reportEnd2;
            return n;
        }

        /// <summary>
        /// The board's rounded scaling, routine <c>0BB6</c>: (v x num + den / 2) / den.
        /// </summary>
        /// <param name="value">
        /// The value to scale.
        /// </param>
        /// <param name="numerator">
        /// The multiplier.
        /// </param>
        /// <param name="denominator">
        /// The divisor.
        /// </param>
        /// <returns>
        /// The scaled value.
        /// </returns>
        private static int ScaleRounded(int value, int numerator, int denominator)
            => (value * numerator + denominator / 2) / denominator;

        // Constants from the TD720 ROM: 0B4A/0B65 use 719 and 1023 (2CFh, 3FFh), 0B80/0B9B use
        // 335 and 779 (14Fh, 30Bh).
        private const int BoardMaxDotX = 719;
        private const int BoardMaxDotY = 335;
        private const int TekMaxX = 1023;
        private const int TekMaxY = 779;

        // The report end bytes, F0A7 and F0A8 on the board. FF means "send nothing". Reset values
        // from 00A2-00AB.
        private byte _reportEnd1 = 0x0D;
        private byte _reportEnd2 = 0xFF;

        // The set-up's Terminal Nationality (5F36 on the main board) and the nationality in force
        // (5821), which start-up copies from it and CSI n U changes. See Tdv2200NationalCharacters.
        private Tdv2200Nationality _nationality = Tdv2200Nationality.Norwegian;
        private int _nationalColumn = (int)Tdv2200Nationality.Norwegian;

        /// <summary>
        /// Gets or sets the set-up's Terminal Nationality. Setting it also makes it the nationality
        /// in force, as the terminal's start-up does (U93 21B2).
        /// </summary>
        public Tdv2200Nationality Nationality
        {
            get => _nationality;
            set
            {
                _nationality = value;
                _nationalColumn = (int)value;
            }
        }

        /// <summary>
        /// Gets the nationality in force (the firmware's 5821), 0 to 15: the set-up value, or what
        /// the host last chose with CSI n U.
        /// </summary>
        public int NationalColumn => _nationalColumn;

        /// <summary>
        /// Reset TDV 2200 to initial state
        /// </summary>
        public override void Reset()
        {
            // The graphics side has its own state - a drawing, plane visibility, the vector
            // decoder's mode - and RIS clears all of it.
            _graphicsModule?.Reset();
            _boardEscapeHeld = false;
            Graphics?.Composite();

            // Call base Reset() first to clear buffer and reset cursor
            base.Reset();

            // TDV2200-specific reset is handled by ResetToInitialState()
            // which is called by base.Reset()
        }

        /// <summary>
        /// Reset TDV 2200 to initial state
        /// </summary>
        public override void ResetToInitialState()
        {
            base.ResetToInitialState();

            // Key Click Off: a fresh 9 S terminal unpacks 5F14 as 01, which is Off (menu order "On,
            // Off"; measured 23 December 2026, RetroCore Tdv2200DefaultSetupTests). The base already
            // starts it off. The 2215 manual's "Key Click On" (5.3) is for the 2215 only.
            KeyClickEnabled = false;

            // G0/G1 default to US ASCII per TDV spec (base.ResetToInitialState already sets this)
            // G2/G3 for special graphics/math characters when explicitly invoked
            _g0CharacterSet = TDVCharacterSets.TDVCharacterSetType.USASCII;
            _g1CharacterSet = TDVCharacterSets.TDVCharacterSetType.USASCII;
            _g2CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsI;
            _g3CharacterSet = TDVCharacterSets.TDVCharacterSetType.GraphicsII;
            _invokedCharacterSet = 0;

            // Start-up copies the set-up nationality into the one in force (U93 21B2).
            _nationalColumn = (int)_nationality;

            // End of Line Wrap is Stop: set-up byte 5F23 is 0 in the factory set-up and in the
            // owner's default (state B). After a character at column 80 the firmware reads 5F23
            // and with 0 leaves the cursor there, so the next character overwrites column 80
            // (U32 94E3-94EB). Spec cases A/B-col79-two and A/B-row24-col79. A host turns wrap
            // on with the End of Line Wrap mode.
            AutoWrapMode = false;
            Cursor.AutoWrap = false;

            // Reset component handlers (may be null during base constructor call)
            CompatibilityHandler?.Reset();
            CharacterSetManager?.Reset();
            Iso646Handler?.Reset();
            InputProcessor?.Reset();

            // Reset graphics and Tektronix modes. The report end bytes go back to the board's reset
            // values, CR and none (00A2-00AB).
            _reportEnd1 = 0x0D;
            _reportEnd2 = 0xFF;

            // ISO646 variant reset is handled by component
        }

        /// <summary>
        /// True while the terminal is in Tektronix graph mode, so a 4014 escape means what it means
        /// on a 4014 rather than what it means to the text terminal.
        /// </summary>
        private bool IsPlottingVectors => _graphicsModule != null && _graphicsModule.InGraphicsMode;

        /// <summary>
        /// Applies a Tektronix line type escape.
        /// </summary>
        /// <param name="final">
        /// The character after the escape.
        /// </param>
        /// <returns>
        /// True when it named a line type and the plotter was set.
        /// </returns>
        /// <remarks>
        /// The TD720 board's own selection (ROM 03BC): ESC ` and ESC a to ESC d pick its five ROM
        /// patterns, ESC x, ESC y and ESC z the three a host defines with ESC / a, b and c. Until
        /// 6 December 2026 this took the five from the ND analysis and drew them with the VT340's
        /// masks, and ignored x, y and z, so NOTIS-BG's dotted grid came out solid. Character size
        /// selection is NOT here: the board's 03BC does not take it.
        /// </remarks>
        private bool TrySelectVectorPattern(char final)
        {
            var module = _graphicsModule;
            if (module == null) return false;

            return module.BoardPatterns.TrySelect(final);
        }

        /// <summary>
        /// Handles an escape sequence, overriding the base to add SS2 and SS3.
        /// </summary>
        /// <param name="parser">
        /// The parser holding the sequence just collected.
        /// </param>
        protected override void HandleEscapeSequence(EscapeSequenceParser parser)
        {
            var final = (char)parser.FinalByte;
            var intermediates = parser.Intermediates;

            // TEKTRONIX LINE TYPES, AND ONLY WHILE THE BEAM IS ON.
            //
            // The ND analysis lists these under "Compatible (standard Tek 4014)": "Line types:
            // Dotted (ESC a), dot-dashed (ESC b), short-dashed (ESC c), long-dashed (ESC d),
            // normal (ESC `)". A TDV2200 is a 4014 as well as a text terminal, so a host plotting
            // a graph selects its line style this way and expects a dashed line.
            //
            // ESC c CLASHES: in alpha mode it is the terminal reset that TDVEmulatorBase already
            // handles, and ND software uses it. Both must work on one machine, so the graph mode
            // decides which meaning applies - a rule the firmware would need too.
            //
            // DERIVED, not quoted: the analysis lists the line types and says nothing about the
            // clash. Ronny's call, 2026-08-18. If a real ND machine ever says otherwise, THIS is
            // the comment to correct.
            if (intermediates.Length == 0 && IsPlottingVectors && TrySelectVectorPattern(final))
            {
                return;
            }

            // ESC 0 to ESC 3: the TD720 board's character size. Its escape handler (ROM 0284,
            // finals 30h-33h to 02F3) serves both its graphics loop and its text loop, so the
            // size is taken while plotting and while the board has the text (after US).
            if (intermediates.Length == 0 && GraphicsBoardFitted && _graphicsModule != null
                && (IsPlottingVectors || _graphicsModule.BoardTakesText)
                && _graphicsModule.TrySelectCharacterSize(final))
            {
                return;
            }

            // ESC A TO ESC L: ONE CHARACTER FROM ONE OF TWELVE GRAPHIC PAGES (U93 2996, jump
            // table 29A8, 29C2-2A13, 2A16). The next host byte c is read as it comes, whatever it
            // is (21F1), and written as code (c - 20h + offset) on character-generator page p,
            // where letter n (A = 1) gives p = (n - 1) / 4 + 1 and offset = ((n - 1) mod 4) x 40h.
            // Spec cases B-esc-41 to B-esc-4C and B-high-9b-43. Not while the board is drawing or
            // has the text: its own escape handler reads those bytes.
            if (intermediates.Length == 0 && final >= 'A' && final <= 'L'
                && !IsPlottingVectors && !(_graphicsModule != null && _graphicsModule.BoardTakesText))
            {
                _graphicPageLetter = final - '@';
                return;
            }

            // Handle ESC Q - Exit 2115 compatibility mode / Enable extended mode
            if (intermediates.Length == 0 && final == 'Q')
            {
                CompatibilityHandler.Set2115CompatibilityMode(false);
                return;
            }

            // Handle ISO646 variant selection (ESC % X where X = N, S, D, F, G, U)
            if (intermediates.Length == 1 && intermediates[0] == '%')
            {
                // Directly set the variant based on the final character
                // Per TDV2115 spec section 9.1
                TDV2200ISO646Variant variant = final switch
                {
                    'I' => TDV2200ISO646Variant.International,
                    'N' => TDV2200ISO646Variant.Norwegian,
                    'S' => TDV2200ISO646Variant.Swedish,
                    'G' => TDV2200ISO646Variant.German,
                    _ => Iso646Handler.CurrentISO646Variant // Keep current if unknown
                };
                Iso646Handler.SetVariant(variant);
                return;
            }

            // Handle SS2/SS3 (C1 control characters via ESC sequences) and LS2/LS3 (locking shifts)
            if (intermediates.Length == 0)
            {
                switch (final)
                {
                    case 'N': // SS2 - Single shift to G2
                        CharacterSetManager.ActivateSS2();
                        return;
                    case 'O': // SS3 - Single shift to G3
                        // The TDV 2200 ROM's ESC O is not a shift into a set: it maps the next
                        // byte onto page 0 codes 00h-1Fh and 80h-9Fh (U93 28D1, see
                        // WriteEscOCharacter).
                        _escOPending = true;
                        return;
                    case 'n': // LS2 - Locking shift to G2
                        InvokeCharacterSet(2);
                        return;
                    case 'o': // LS3 - Locking shift to G3
                        InvokeCharacterSet(3);
                        return;
                }
            }

            // Call base class for other ESC sequences (including RIS 'c')
            base.HandleEscapeSequence(parser);
        }

        /// <summary>
        /// Handle CSI sequences - override to handle rectangle operations
        /// </summary>
        protected override void HandleCsiSequence(EscapeSequenceParser parser)
        {
            var final = (char)parser.FinalByte;
            var parameters = parser.Parameters;
            var privateMarker = parser.PrivateMarker;

            // Handle query sequences FIRST (before other sequences)
            // This ensures DA, CPR, DSR, and mode queries are processed
            if (HandleQuerySequence(final, parameters, privateMarker, parser))
            {
                return;
            }

            // Handle TDV2200-specific sequences (rectangle operations, etc.).
            //
            // ONLY when the sequence carries no intermediate byte. Every TDV2200-specific final
            // below is intermediate-free, while several STANDARD sequences share those finals and
            // are told apart precisely by an intermediate: DECSCA is CSI Ps " q and DECSCUSR is
            // CSI Ps SP q, both of which NDDLWA ('q', Delete Lines in Work Area) was swallowing
            // whole. Without this guard a 2200 silently ate them and did a work-area delete
            // instead — a wrong action, not merely a missing one.
            if (parser.Intermediates.Length == 0 && privateMarker == 0 && final == 'U')
            {
                SelectNationality(parameters);
                return;
            }

            if (parser.Intermediates.Length == 0 && privateMarker == 0 && HandleFirmwareCursorMove(final, parameters))
            {
                return;
            }

            if (parser.Intermediates.Length == 0 && HandleTDV2200Sequence(final, parameters, privateMarker))
            {
                return;
            }

            // Fall back to base TDV handling
            base.HandleCsiSequence(parser);
        }

        // The firmware's cursor-move limits, main board ROM U93 2442: a row from 1 to 25 (19h) and
        // a column from 1 to 80 (50h). Anything outside is refused, never clamped.
        private const int FirmwareRows = 25;
        private const int FirmwareColumns = 80;

        /// <summary>
        /// CUU, CUD, CUF, CUB and CUP as the TDV 2200/9 S firmware does them: a move that would
        /// leave the screen does nothing at all, the cursor is never stopped at the edge.
        /// </summary>
        /// <remarks>
        /// <para><b>Read in main board ROM U93 (965090-24), 9 December 2026</b></para>
        /// The cursor is kept 1-based (5E16 column, 5E17 row) and every move ends in 2442, which
        /// moves the cursor only when the row is 01h-19h and the column 01h-50h, and otherwise
        /// returns with the cursor where it was:
        ///  - CUU (35D3) and CUD (35E8) take the FIRST parameter, 0 or none meaning 1 (39EF), drop
        ///    the whole command when it is 19h or more, then subtract or add it to the row.
        ///  - CUF (35FB) and CUB (360E) do the same on the column with a limit of 50h.
        ///  - CUP (3623) starts at row 1 column 1, takes the LAST parameter as the column (39F7
        ///    reads the parameters from the last one backwards); a last parameter of 0, or none,
        ///    leaves 1;1. Only then is the parameter before it the row, so CSI 5 H is row 1 column
        ///    5, and a row of 0 is refused by 2442.
        ///  - A parameter over 255 drops the whole sequence (CSI parser 28A6, 28AE).
        /// The finals are dispatched from the table at 34B0, which holds only 40h-5Fh; f (HVP) is
        /// not in it and does nothing, and neither does b (REP): the lower-case finals the firmware
        /// takes are only g, n, h, l, m and i (checked at 350D), all others go to 28B5, which does
        /// nothing. The measured cases agree: B-cup-5H, B-move-30B, B-move-90C,
        /// B-csi-2-41 (host-sequences.json).
        /// </remarks>
        /// <param name="final">
        /// The final byte.
        /// </param>
        /// <param name="parameters">
        /// The parameters, an empty one read as 0.
        /// </param>
        /// <returns>
        /// True when the sequence was one of these and has been handled.
        /// </returns>
        private bool HandleFirmwareCursorMove(char final, ReadOnlySpan<int> parameters)
        {
            if (final != 'A' && final != 'B' && final != 'C' && final != 'D' && final != 'H' && final != 'f' && final != 'b')
            {
                return false;
            }

            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i] > 255) return true;
            }

            if (final == 'f' || final == 'b') return true;

            int row = Cursor.Row + 1;
            int column = Cursor.Column + 1;
            if (final == 'H')
            {
                row = 1;
                column = 1;
                int last = parameters.Length > 0 ? parameters[parameters.Length - 1] : 0;
                if (last != 0)
                {
                    column = last;
                    if (parameters.Length >= 2) row = parameters[parameters.Length - 2];
                }
            }
            else
            {
                int count = parameters.Length > 0 && parameters[0] != 0 ? parameters[0] : 1;
                int limit = final == 'A' || final == 'B' ? 0x19 : 0x50;
                if (count >= limit) return true;

                if (final == 'A') row -= count;
                else if (final == 'B') row += count;
                else if (final == 'C') column += count;
                else column -= count;
            }

            if (row < 1 || row > FirmwareRows || column < 1 || column > FirmwareColumns) return true;
            if (row > Height || column > Width) return true;

            Cursor.MoveTo(row - 1, column - 1);
            return true;
        }

        /// <summary>
        /// CSI n U: chooses the nationality in force, as U93 34F0 does.
        /// </summary>
        /// <remarks>
        /// The count is the first parameter, 0 or none meaning 1 (39EF). 20 puts back the set-up
        /// nationality (3504: 5F36 into 5821), 17 or more otherwise does nothing (28B5), and 1 to
        /// 16 choose column n - 1 of the national table.
        /// </remarks>
        /// <param name="parameters">
        /// The parameters.
        /// </param>
        private void SelectNationality(ReadOnlySpan<int> parameters)
        {
            for (int i = 0; i < parameters.Length; i++)
            {
                if (parameters[i] > 255) return;
            }

            int n = parameters.Length > 0 && parameters[0] != 0 ? parameters[0] : 1;
            if (n == 20)
            {
                _nationalColumn = (int)_nationality;
                return;
            }

            if (n >= 17) return;
            _nationalColumn = n - 1;
        }

        /// <summary>
        /// Handles TDV2200-specific CSI sequences (rectangle operations, work areas, etc.)
        /// </summary>
        private bool HandleTDV2200Sequence(char final, ReadOnlySpan<int> parameters, byte privateMarker)
        {
            // The rectangle and work-area finals, shared with the other models (TDVEmulatorBase);
            // the 2200 also decodes NDAAR, NDRAR and NDFC (ExtraRectangleFinals).
            if (HandleRectangleSequence(final, parameters))
            {
                return true;
            }

            switch (final)
            {
                case '>': // TDV2200 mode control
                    HandleModeControl(parameters);
                    return true;

                case 'p': // NDLIWA - Insert Lines in Work Area
                    HandleInsertLinesInWorkArea(parameters);
                    return true;

                case 'q': // NDDLWA - Delete Lines in Work Area
                    HandleDeleteLinesInWorkArea(parameters);
                    return true;

                case 's': // NDICHE - Insert Characters with Extent
                    HandleInsertCharactersWithExtent(parameters);
                    return true;

                case 't': // NDDCHE - Delete Characters with Extent
                    HandleDeleteCharactersWithExtent(parameters);
                    return true;

                // Lamp control, as the TDV 2200/9 S firmware (Rev. Lev. 22, 8085) does it, NOT the
                // DEC scroll SU/SD that every other terminal does with these finals
                // (TerminalEmulatorBase keeps those). TDV 2200/9 User's Guide section 11.2:
                // CSI n;... S set lamp, CSI n;... T blink lamp, CSI n;... R clear lamp. Firmware:
                // S at 3527 (calls 004C, on), T at 3595 (calls 0052, blink), R at 355E (calls 004F,
                // off). None of them scrolls.
                case 'S' when privateMarker == 0:
                    SetLampsFromCsi(parameters, TDVMessageLampState.Lit);
                    return true;

                case 'T' when privateMarker == 0:
                    SetLampsFromCsi(parameters, TDVMessageLampState.Blinking);
                    return true;

                case 'R' when privateMarker == 0:
                    SetLampsFromCsi(parameters, TDVMessageLampState.Off);
                    return true;

                default:
                    return false;
            }
        }




        /// <summary>
        /// CSI n;... S, T and R: sets each lamp named to on, blinking or off, the way the
        /// firmware at 3527, 3595 and 355E walks the numbers.
        /// </summary>
        /// <remarks>
        /// The rules, from the new-planc session's reading of those routines (their C core,
        /// RetroTermWeb c/src/tdv2200.c firmware_lamps, test csi_lamps); not checked against
        /// the ROM bytes here:
        /// the numbers are taken LAST to FIRST; a number of 9 or more ends the sequence there,
        /// so the numbers before it in the text are dropped; 1 to 8 are lamps (the firmware
        /// drives 1 to 8 through port 11, routines at 0CEE, 0CFB and 0D0F), but the keyboard
        /// has only four, so 5 to 8 change nothing here; 0, or no number at all, is every lamp
        /// for R and nothing for S and T. User's Guide section 11.2 note 1 says the same for
        /// the no-number case.
        /// </remarks>
        /// <param name="parameters">
        /// The lamp numbers as written.
        /// </param>
        /// <param name="state">
        /// What to set each to.
        /// </param>
        private void SetLampsFromCsi(ReadOnlySpan<int> parameters, TDVMessageLampState state)
        {
            // No number at all is read as one number 0, as the firmware does.
            int last = parameters.Length > 0 ? parameters.Length - 1 : 0;
            for (int i = last; i >= 0; i--)
            {
                int lamp = i < parameters.Length ? parameters[i] : 0;
                if (lamp > 8) return;

                if (lamp == 0)
                {
                    if (state == TDVMessageLampState.Off) MessageLEDs.Clear();
                    continue;
                }

                SetLamp(lamp, state);
            }
        }

        // One lamp, 1 to 4; 5 to 8 have no lamp on this keyboard and change nothing.
        private void SetLamp(int lamp, TDVMessageLampState state)
        {
            if (lamp < 1 || lamp > TDVMessageLEDs.LampCount) return;
            switch (state)
            {
                case TDVMessageLampState.Lit: MessageLEDs.Light(lamp); break;
                case TDVMessageLampState.Blinking: MessageLEDs.Blink(lamp); break;
                default: MessageLEDs.ClearLamp(lamp); break;
            }
        }

        // True between DCS L and its end.
        private bool _dcsLamp;

        // The bytes after the L: n then s. More than two means a bad string.
        private int _dcsLampLength;
        private byte _dcsLampNumber;
        private byte _dcsLampState;

        /// <summary>
        /// Start of a DCS. DCS L n s ST is lamp control; any other DCS goes to the base class.
        /// </summary>
        /// <remarks>
        /// TDV 2200/9 S firmware at 8B9E: lamp n, 1 to 4; s 0 off, 1 on, 2 blink, any other s
        /// does nothing (8BBD to 8BDC). One lamp per string. The TDV 1200 manual (ND-12054-1,
        /// chapter 5) lists the same sequence, "LED control (included for historical reasons)",
        /// but only the TDV 2200 gets it here.
        /// Two firmware rules are not done (docs/BUGS.md): a wrong n (8BA3, 8BA4) makes what
        /// follows ordinary input, and a byte other than ESC after s (8BB1) is taken and ends
        /// the string. Both need the shared escape reader to end a DCS early, which it cannot.
        /// </remarks>
        /// <param name="parser">
        /// The parser, positioned at the end of the DCS introducer.
        /// </param>
        protected override void HandleDCSSequence(EscapeSequenceParser parser)
        {
            if (parser.FinalByte == (byte)'L' && parser.Intermediates.Length == 0 && parser.Parameters.Length == 0)
            {
                _dcsLamp = true;
                _dcsLampLength = 0;
                return;
            }

            _dcsLamp = false;
            base.HandleDCSSequence(parser);
        }

        /// <summary>
        /// DCS payload. For DCS L the bytes are kept until the end of the string.
        /// </summary>
        /// <param name="data">
        /// Payload bytes; valid only for this call.
        /// </param>
        protected override void HandleDCSData(ReadOnlySpan<byte> data)
        {
            if (!_dcsLamp)
            {
                base.HandleDCSData(data);
                return;
            }

            for (int i = 0; i < data.Length; i++)
            {
                if (_dcsLampLength == 0) _dcsLampNumber = data[i];
                else if (_dcsLampLength == 1) _dcsLampState = data[i];
                _dcsLampLength++;
            }
        }

        /// <summary>
        /// End of a DCS. For DCS L, sets the lamp when the string was exactly n s.
        /// </summary>
        protected override void HandleDCSEnd()
        {
            if (!_dcsLamp)
            {
                base.HandleDCSEnd();
                return;
            }

            _dcsLamp = false;
            bool numberOk = _dcsLampNumber >= (byte)'1' && _dcsLampNumber <= (byte)'4';
            if (_dcsLampLength != 2 || !numberOk)
            {
                CountUnrecognisedSequence("DCS L error");
                return;
            }

            switch (_dcsLampState)
            {
                case (byte)'0': SetLamp(_dcsLampNumber - '0', TDVMessageLampState.Off); break;
                case (byte)'1': SetLamp(_dcsLampNumber - '0', TDVMessageLampState.Lit); break;
                case (byte)'2': SetLamp(_dcsLampNumber - '0', TDVMessageLampState.Blinking); break;
                default: break; // any other s does nothing (8BBD to 8BDC)
            }
        }

        /// <summary>
        /// Handles NDLIWA - Insert Lines in Work Area
        /// Format: ESC[n p
        /// Inserts n blank lines at the current cursor position within the work area
        /// </summary>
        private void HandleInsertLinesInWorkArea(ReadOnlySpan<int> parameters)
        {
            var count = parameters.Length > 0 ? Math.Max(1, parameters[0]) : 1;
            var (left, top, right, bottom) = WorkAreas.GetCurrentWorkArea();

            // Only insert lines if cursor is within work area
            if (Cursor.Row >= top && Cursor.Row <= bottom)
            {
                // Insert count lines at cursor position, scrolling down within work area
                for (int i = 0; i < count && Cursor.Row + i <= bottom; i++)
                {
                    Buffer.ScrollDown(Cursor.Row, bottom);
                }
                OnInvalidated();
            }
        }

        /// <summary>
        /// Handles NDDLWA - Delete Lines in Work Area
        /// Format: ESC[n q
        /// Deletes n lines at the current cursor position within the work area
        /// </summary>
        private void HandleDeleteLinesInWorkArea(ReadOnlySpan<int> parameters)
        {
            var count = parameters.Length > 0 ? Math.Max(1, parameters[0]) : 1;
            var (left, top, right, bottom) = WorkAreas.GetCurrentWorkArea();

            // Only delete lines if cursor is within work area
            if (Cursor.Row >= top && Cursor.Row <= bottom)
            {
                // Delete count lines at cursor position, scrolling up within work area
                for (int i = 0; i < count && Cursor.Row <= bottom; i++)
                {
                    Buffer.ScrollUp(Cursor.Row, bottom);
                }
                OnInvalidated();
            }
        }

        /// <summary>
        /// Handles NDICHE - Insert Characters with Extent
        /// Format: ESC[n s
        /// Inserts n blank characters at cursor position, shifting existing characters right
        /// </summary>
        private void HandleInsertCharactersWithExtent(ReadOnlySpan<int> parameters)
        {
            var count = parameters.Length > 0 ? Math.Max(1, parameters[0]) : 1;
            var row = Cursor.Row;
            var col = Cursor.Column;

            // Shift characters to the right
            for (int c = Width - 1; c >= col + count; c--)
            {
                Buffer[row, c] = Buffer[row, c - count];
            }

            // Clear the inserted positions
            for (int c = col; c < col + count && c < Width; c++)
            {
                ref var cell = ref Buffer[row, c];
                cell.Codepoint = ' ';
                cell.CharacterSet = 0;  // no ROM address left behind (TdvCharacterGenerator)
                cell.Attributes = CharacterAttributes.None;
            }

            OnInvalidated();
        }

        /// <summary>
        /// Handles NDDCHE - Delete Characters with Extent
        /// Format: ESC[n t
        /// Deletes n characters at cursor position, shifting remaining characters left
        /// </summary>
        private void HandleDeleteCharactersWithExtent(ReadOnlySpan<int> parameters)
        {
            var count = parameters.Length > 0 ? Math.Max(1, parameters[0]) : 1;
            var row = Cursor.Row;
            var col = Cursor.Column;

            // Shift characters to the left
            for (int c = col; c < Width - count; c++)
            {
                Buffer[row, c] = Buffer[row, c + count];
            }

            // Clear the positions at the end
            for (int c = Width - count; c < Width; c++)
            {
                ref var cell = ref Buffer[row, c];
                cell.Codepoint = ' ';
                cell.CharacterSet = 0;  // no ROM address left behind (TdvCharacterGenerator)
                cell.Attributes = CharacterAttributes.None;
            }

            OnInvalidated();
        }

        /// <summary>
        /// Records a CSI n greater-than sequence, which this terminal does not implement.
        /// </summary>
        /// <param name="parameters">
        /// The sequence's numeric parameters.
        /// </param>
        /// <remarks>
        /// <para><b>It used to act on four modes, and none of them has a source</b></para>
        /// Until 25 August 2026 this switch read 0 and 1 as enabling and disabling a graphics
        /// extension, and 2 and 3 as entering and leaving Tektronix mode. Searched for on that day:
        /// the ND graphic terminal analysis in the Tektronix spec folder, the TDV1200 graphics
        /// library reference, and the comprehensive TDV reference in docs. None of the three names
        /// such a sequence at all. It is our own invention, the same way the <c>?3 DECCOLM</c> entry
        /// in the TDV reference turned out to be.
        /// <para><b>And the numbering looks borrowed from a different sequence family</b></para>
        /// The ND analysis DOES have a mode 2 and a mode 3 - under <c>ESC "</c>, where 2 sets the
        /// WRITE MODE (replace, OR, XOR, complement) and 3 sets the LINE STYLE. Neither has anything
        /// to do with Tektronix. The likeliest story is that those numbers were carried over to the
        /// wrong introducer, which is a good reason not to guess again.
        /// <para><b>Why counting beats acting</b></para>
        /// A real ND host that sends this now shows up in <c>UNHANDLED</c> with its parameters, and
        /// the true meaning can be read off a machine instead of invented. Acting on a guess is what
        /// made the capability strings lie for as long as they did.
        /// </remarks>
        private void HandleModeControl(ReadOnlySpan<int> parameters)
        {
            CountUnrecognisedSequence(parameters.Length == 0
                ? "CSI >"
                : "CSI " + parameters[0] + " >");
        }

        // ESC # 3/4/5/6 (DECDHL/DECSWL/DECDWL) is TerminalEmulatorBase.HandleLineSize now.
        // The override here was the same switch as the shared one; its only difference was
        // calling SetLineWidth(Single) after SetLineHeight(Single) on ESC # 5, which clears
        // DoubleWidth a second time — SetLineHeight already clears all three double-size
        // attributes. TDV1200 carried a third copy behind four one-line private helpers.

        /// <summary>
        /// Handle device attributes query - respond with TDV 2200 identification
        /// </summary>
        protected override string HandleDeviceAttributesQuery()
        {
            if (CompatibilityHandler.Is2115CompatibilityMode)
            {
                return "\x1b[?115;0c"; // TDV 2115/2215 firmware ID
            }
            else
            {
                return "\x1b[?220;0c"; // TDV 2200 firmware ID
            }
        }

        /// <summary>
        /// Handle secondary device attributes query
        /// </summary>
        protected override string HandleSecondaryDeviceAttributesQuery()
        {
            if (CompatibilityHandler.Is2115CompatibilityMode)
            {
                return "\x1b[>115;0;0c"; // TDV 2115 secondary attributes
            }
            else
            {
                return "\x1b[>220;0;0c"; // TDV 2200 secondary attributes
            }
        }

        /// <summary>
        /// ESC Z: the TDV 2200 sends nothing back.
        /// </summary>
        /// <returns>
        /// An empty string, which TDVEmulatorBase takes as "no reply".
        /// </returns>
        /// <remarks>
        /// Measured on the terminal's firmware (shared TDV 2200 spec, cases A-esc-Z and B-esc-Z): the
        /// terminal sends nothing for ESC Z. RetroTerm used to answer ESC [ ? 220 ; 0 c (or ?115 in
        /// 2115 mode), the shape of DEC's identify reply with numbers no source gave. Ronny decided
        /// on 7 December 2026 to follow the firmware on the TDV 2200; the VT, ANSI and xterm
        /// terminals keep their answers.
        /// </remarks>
        protected override string HandleTerminalIdentification() => string.Empty;

        /// <summary>
        /// The queries the TDV 2200 firmware leaves unanswered, and its own cursor report.
        /// </summary>
        /// <param name="final">
        /// The CSI final byte.
        /// </param>
        /// <param name="parameters">
        /// The CSI parameters.
        /// </param>
        /// <param name="privateMarker">
        /// The private marker, 0 when none.
        /// </param>
        /// <param name="parser">
        /// The parser, for the intermediates.
        /// </param>
        /// <returns>
        /// True when the sequence was taken here.
        /// </returns>
        /// <remarks>
        /// Measured on the firmware (shared TDV 2200 spec, 7 December 2026), set-up state B:
        ///  - CSI c and CSI 0 c send nothing (B-csi-c, B-csi-0c). Used to answer ESC [ ? 220 ; 0 c.
        ///  - CSI 5 n sends nothing (B-csi-5n). Used to answer ESC [ 0 n.
        ///  - CSI x sends nothing (B-csi-x, B-csi-78). Used to answer the TDV 1200 manual's NDRQ report.
        ///  - CSI 6 n answers ESC [ row ; column R with two digits each, counted from 1: from row 3,
        ///    column 7 it sends ESC [ 04 ; 08 R (B-csi-6n-r3c7). Used to send ESC [ 4 ; 8 R.
        /// CSI > c (secondary attributes) is not in the spec and keeps its old answer.
        /// Ronny's decision, 7 December 2026: follow the firmware on the TDV 2200, and the VT, ANSI
        /// and xterm terminals keep answering.
        /// </remarks>
        protected override bool HandleQuerySequence(char final, ReadOnlySpan<int> parameters, byte privateMarker, EscapeSequenceParser parser)
        {
            if (privateMarker == 0 && parser.Intermediates.Length == 0)
            {
                int first = parameters.Length > 0 ? parameters[0] : 0;
                switch (final)
                {
                    case 'c':
                        if (first == 0) return true;
                        break;
                    case 'x':
                        return true;
                    case 'n':
                        if (first == 5) return true;
                        if (first == 6)
                        {
                            SendResponse($"\x1b[{Cursor.Row + 1:D2};{Cursor.Column + 1:D2}R");
                            return true;
                        }

                        break;
                }
            }

            return base.HandleQuerySequence(final, parameters, privateMarker, parser);
        }

        // TWO OVERRIDES USED TO SIT HERE AND BOTH ARE GONE, 11 September 2026.
        //
        // HandleNDPrivateSequence claimed mode 40 as "TDV 2115 compatibility mode" and passed
        // everything else on. Mode 40 is PCF, the printer code format, in TDV 2215 Functional
        // Specifications section 8.7.1, and it does not exist at all on the ND Display Terminal
        // 1200. It reached this file from a document in docs\ that cites no source. The 2115
        // switch is mode 66, it carries NO private marker, and RESET is the 2115 side of it - the
        // base class handles it and quotes the manuals for why.
        //
        // GetModeState answered DECRQM, which no TDV manual describes. See
        // docs\TDV-MODES-AND-REPORTS-FROM-THE-MANUALS.md. TerminalEmulatorBase still answers
        // DECRQM for this emulator, with DEC's numbers and DEC's values, as our own extension.

        #endregion

        #region Properties

        /// <summary>
        /// Gets whether TDV 2115 compatibility mode is active
        /// </summary>

        /// <summary>
        /// Video display state
        /// </summary>
        public bool VideoOn => CompatibilityHandler.VideoOn;

        /// <summary>
        /// STX has switched the video off: the picture is blank and the character memory keeps
        /// the text, until ETX. Measured on the real TDV 2200/9 S firmware, 23 December 2026
        /// (docs\spec\TDV1200\ROM\measured-open-cases-2026-12-23.txt, case 3): VOF (control
        /// port 2 bit 3) on and 5E19 = 01 after STX, in states A and B, still so 2,000,000
        /// instructions later; both back off after ETX.
        /// </summary>
        protected override bool TextVideoOff => !CompatibilityHandler.VideoOn;

        /// <summary>
        /// Where each character set starts in the U63 character ROM, in glyphs, by
        /// <see cref="TerminalCell.FontNumber"/>. A glyph's place divided by 256 is its page, the
        /// attribute byte's top two bits; the rest is the byte the terminal stores.
        /// </summary>
        /// <remarks>
        /// The font's glyphs (FontTDV2200.fontNumOffset) are U63's characters in ROM order. Sets 5 to 7
        /// and 1 reach pages 2 and 3, written only by ESC E to ESC L (12 December 2026). Moved here
        /// from the spec suite (Tdv2200SpecHostSequenceTests), which reads the screen through
        /// <see cref="TryGetStoredBytes"/> and checks these numbers against the measured 9 S cells.
        /// </remarks>
        private static readonly int[] U63FontStart = { 0, 0x380, 0x80, 0x100, 0x180, 0x200, 0x280, 0x300 };

        /// <summary>
        /// The two bytes the TDV 2200/9 S holds for a screen cell: the stored character and the
        /// attribute byte, page bits included.
        /// </summary>
        /// <param name="row">
        /// Row, zero based.
        /// </param>
        /// <param name="column">
        /// Column, zero based.
        /// </param>
        /// <param name="stored">
        /// The stored character byte.
        /// </param>
        /// <param name="attribute">
        /// The attribute byte: bits 6 and 7 the page, the low bits the rendition (0Fh an attribute
        /// mark, 0Eh double width).
        /// </param>
        /// <returns>
        /// False when the cell holds something the terminal cannot store (a character from outside
        /// its character ROM), or the cell is outside the screen.
        /// </returns>
        /// <remarks>
        /// RetroTerm keeps a cell as its character set and the code into the character ROM; the
        /// page and byte follow from where that set starts in U63 (Ronny's decision, 24 December
        /// 2026, that print screen and Printer Mode LOG use the stored byte). The rendition bits are
        /// the four SO / SGR bits (firmware findings, Attributes): 1 inverse, 2 low intensity,
        /// 4 underline, 8 blink.
        /// </remarks>
        public bool TryGetStoredBytes(int row, int column, out byte stored, out byte attribute)
        {
            stored = 0;
            attribute = 0;
            if (!Buffer.TryGetCell(row, column, out TerminalCell cell)) return false;

            int page = 0;
            uint code;
            if (TdvCharacterGenerator.HasRomCode(cell) && cell.FontNumber <= 7)
            {
                int glyph = U63FontStart[cell.FontNumber] + TdvCharacterGenerator.RomCode(cell);
                page = glyph >> 8;
                code = (uint)(glyph & 0xFF);
            }
            else
            {
                code = cell.Codepoint;
                if (code > 0xFF || cell.FontNumber != 0) return false;
            }

            int low;
            CharacterAttributes a = cell.Attributes;
            if ((a & CharacterAttributes.Hidden) != 0)
            {
                low = 0x0F;
            }
            else if ((a & CharacterAttributes.DoubleWidth) != 0)
            {
                low = 0x0E;
            }
            else
            {
                low = 0;
                if ((a & CharacterAttributes.Reverse) != 0) low |= 0x01;
                if ((a & CharacterAttributes.Dim) != 0) low |= 0x02;
                if ((a & CharacterAttributes.Underline) != 0) low |= 0x04;
                if ((a & CharacterAttributes.Blink) != 0) low |= 0x08;
            }

            stored = (byte)code;
            attribute = (byte)((page << 6) | low);
            return true;
        }

        /// <summary>
        /// Print screen as the 9 S firmware does it (U32 9923), instead of the DEC rules.
        /// </summary>
        /// <remarks>
        /// A form feed when bit 0 of Printer Form-feed is set (992C), CR, then every row by
        /// <see cref="PrintStoredRow"/>, then a form feed when bit 1 is set (993E). The DEC extent
        /// and form feed modes (DECPEX, DECPFF) are not the 2200's and play no part.
        /// </remarks>
        protected override void PrintScreen()
        {
            var sink = PrintSink;
            if (sink == null) return;

            if ((PrinterFormFeed & 1) != 0) sink.FormFeed();
            ReadOnlySpan<byte> cr = stackalloc byte[] { 0x0D };
            sink.Write(cr);
            for (int row = 0; row < Height; row++) PrintStoredRow(sink, row);
            if ((PrinterFormFeed & 2) != 0) sink.FormFeed();
        }

        /// <summary>
        /// Printer Mode LOG: prints the cursor's row, as U32 9587 -> 9918 (the print-screen row loop
        /// for one row, no CR before it). Nothing in the other printer modes.
        /// </summary>
        private void LogRow()
        {
            if (PrinterModeSwitch != 2) return;
            var sink = PrintSink;
            if (sink == null) return;
            PrintStoredRow(sink, Cursor.Row);
        }

        /// <summary>
        /// The end-of-line wrap prints the row in Printer Mode LOG (U32 94F5, and 9507 on the bottom
        /// row in Roll mode; in Page mode the wrap stops there before 9587).
        /// </summary>
        /// <param name="row">
        /// The full row being left.
        /// </param>
        protected override void OnRowWrapping(int row)
        {
            if (PrinterModeSwitch != 2) return;
            var sink = PrintSink;
            if (sink == null) return;
            PrintStoredRow(sink, row);
        }

        /// <summary>
        /// Media copy: in Printer Mode LOG every CSI i is ignored (U93 3BAC, 5F28 = 2), print screen
        /// and the CSI 5 i relay among them.
        /// </summary>
        /// <param name="privateMarker">
        /// The private marker, 0 for none.
        /// </param>
        /// <param name="parameter">
        /// The first parameter.
        /// </param>
        protected override void HandleMediaCopy(byte privateMarker, int parameter)
        {
            if (PrinterModeSwitch == 2) return;
            base.HandleMediaCopy(privateMarker, parameter);
        }

        /// <summary>
        /// One row as the firmware's print loop sends it (U32 994F-999F), then CR LF.
        /// </summary>
        /// <param name="sink">
        /// The printer.
        /// </param>
        /// <param name="row">
        /// Row, zero based.
        /// </param>
        /// <remarks>
        /// A cell is blank when its attribute top bits are 2 or 3 or its low six bits are 0Fh (995B,
        /// 9966), or, with top bits 0, when its byte is below 21h or from 80h up (9975, 997A). Top
        /// bits 1 go through the printer table (99D5, <see cref="Tdv2200PrinterTable"/>) at the
        /// national column. Blanks are held back and sent as spaces only before the next printed
        /// byte (99A7), so a row ends with no spaces. A cell with no stored byte (see
        /// <see cref="TryGetStoredBytes"/>) is counted where UNHANDLED shows it and not printed.
        /// </remarks>
        private void PrintStoredRow(IPrintSink sink, int row)
        {
            Span<byte> line = stackalloc byte[(Width * 2) + 2];
            int used = 0;
            int blanks = 0;
            for (int column = 0; column < Width; column++)
            {
                if (!TryGetStoredBytes(row, column, out byte stored, out byte attribute))
                {
                    CountUnrecognisedSequence("print screen: a cell with no TDV 2200 stored byte");
                    blanks++;
                    continue;
                }

                int top = attribute >> 6;
                byte send;
                if (top >= 2 || (attribute & 0x3F) == 0x0F)
                {
                    blanks++;
                    continue;
                }

                if (top == 1)
                {
                    send = Tdv2200PrinterTable.PrinterByte(stored, NationalColumn);
                }
                else if (stored < 0x21 || stored >= 0x80)
                {
                    blanks++;
                    continue;
                }
                else
                {
                    send = stored;
                }

                for (; blanks > 0; blanks--) line[used++] = 0x20;
                line[used++] = send;
            }

            line[used++] = 0x0D;
            line[used++] = 0x0A;
            sink.Write(line.Slice(0, used));
        }

        /// <summary>
        /// Lamps 1 to 3 as ENQ, ACK and NAK light them, read from the TDV 2200's one lamp byte.
        /// </summary>
        /// <remarks>
        /// The 9 S firmware keeps every keyboard lamp in one byte: ENQ, ACK and NAK set bits 0, 1 and 2,
        /// the same bits CSI 1, 2 and 3 S set, and SYN and Ctrl+CLEAR clear them whichever lit them
        /// (measured 23 December 2026, RetroCore Tdv2200EnqAckNakLampTests; BUGS.md B81). So on the
        /// 2200 these are the message lamps 1 to 3, lit or blinking, not a second set of lamps.
        /// </remarks>
        public override (bool L1, bool L2, bool L3) KeyboardLights =>
            (MessageLEDs.GetState(1) != TDVMessageLampState.Off,
             MessageLEDs.GetState(2) != TDVMessageLampState.Off,
             MessageLEDs.GetState(3) != TDVMessageLampState.Off);

        /// <summary>
        /// LED states (3 LEDs)
        /// </summary>
        public bool[] Leds => CompatibilityHandler.Leds;

        /// <summary>
        /// Whether this terminal draws Tektronix vectors. Always true.
        /// </summary>
        /// <remarks>
        /// It is not a mode and never was. <see cref="ConsumeGraphicsByte"/> offers every byte to
        /// the vector decoder in Ground state, unconditionally, so a plot draws whether or not any
        /// sequence asked for it - which is correct, because GS is what puts a 4014 into graph mode
        /// and there is nothing else to switch on.
        ///
        /// Kept as a property rather than deleted so the answer is stated somewhere rather than
        /// merely being true by accident.
        /// </remarks>
        public bool DrawsTektronixVectors => true;

        /// <summary>
        /// Current ISO646 variant
        /// </summary>
        public TDV2200ISO646Variant CurrentISO646Variant => Iso646Handler.CurrentISO646Variant;

        // Test compatibility properties
        public new object CharacterSets => new TDVCharacterSetsWrapper();

        #endregion

        #region Character Set Variant (ISO 646)

        #endregion

        #region Graphics Extension Operations

        // NOT IMPLEMENTED, on purpose, and it says so by throwing (docs/BUGS.md B35).
        // The operations of the TDV 2200 graphics extension are defined in "TDV 2200 S Reference
        // Manual for Graphics" (ND number 401616, listed in the TDV 2200/9 User's Guide's table of
        // related manuals). That manual is not held in docs/spec, and nothing else held says what
        // an operation number means. Nothing in the program calls these methods; CSI 1 > reaches
        // HandleModeControl, which counts it as unrecognised. These used to be empty bodies that
        // silently "succeeded", with a test that asserted nothing.

        /// <summary>
        /// A TDV 2200 graphics extension operation, by name. Not implemented: throws.
        /// </summary>
        /// <param name="operation">The operation.</param>
        /// <exception cref="NotImplementedException">
        /// Always, until the graphics manual (ND 401616) is found; see docs/BUGS.md B35.
        /// </exception>
        public void HandleGraphicsExtensionOperation(string operation)
        {
            throw new NotImplementedException(GraphicsExtensionNotImplemented);
        }

        /// <summary>
        /// A TDV 2200 graphics extension operation, by name, with parameters. Not implemented: throws.
        /// </summary>
        /// <param name="operation">The operation.</param>
        /// <param name="parameters">Its parameters.</param>
        /// <exception cref="NotImplementedException">
        /// Always, until the graphics manual (ND 401616) is found; see docs/BUGS.md B35.
        /// </exception>
        public void HandleGraphicsExtensionOperation(string operation, string parameters)
        {
            throw new NotImplementedException(GraphicsExtensionNotImplemented);
        }

        /// <summary>
        /// A TDV 2200 graphics extension operation, by number. Not implemented: throws.
        /// </summary>
        /// <param name="operation">The operation number.</param>
        /// <param name="parameters">Its parameters.</param>
        /// <exception cref="NotImplementedException">
        /// Always, until the graphics manual (ND 401616) is found; see docs/BUGS.md B35.
        /// </exception>
        public void HandleGraphicsExtensionOperation(int operation, int[] parameters)
        {
            throw new NotImplementedException(GraphicsExtensionNotImplemented);
        }

        private const string GraphicsExtensionNotImplemented =
            "TDV 2200 graphics extension operations are not implemented: the manual that defines them "
            + "(TDV 2200 S Reference Manual for Graphics, ND 401616) is not held. See docs/BUGS.md B35.";

        /// <summary>
        /// Get terminal type string
        /// </summary>
        public override string GetTerminalType()
        {
            // BOTH UNCONDITIONAL, because both are unconditionally true. These used to be gated on
            // two flags set by CSI n greater-than, a sequence with no source anywhere - so the
            // terminal reported no Tektronix until an invented sequence arrived, while happily
            // drawing vectors the whole time.
            var type = "TDV2200+GRAPHICS+TEKTRONIX";

            type += $"+ISO646_{Iso646Handler.CurrentISO646Variant}";

            return type;
        }

        /// <summary>
        /// Get terminal capabilities
        /// </summary>
        public override string GetTerminalCapabilities()
        {
            var capabilities = "TDV2200+GRAPHICS+TEKTRONIX";

            capabilities += $"+ISO646_{Iso646Handler.CurrentISO646Variant}";
            capabilities += "+NDGRAPHICS+NDWORKAREA+NDPROTECTED+NDLEDS+NDPUSHKEYS";

            return capabilities;
        }

        /// <summary>
        /// Handle keyboard input with TDV key mapping
        /// </summary>
        public void HandleKeyPress(string keyName, bool shift = false, bool ctrl = false, bool alt = false)
        {
            // Handle regular ASCII keys directly (A-Z, 0-9, etc.)
            if (keyName.Length == 1 && char.IsLetterOrDigit(keyName[0]))
            {
                // For regular ASCII keys, send them directly
                var ch = keyName[0];
                if (shift && char.IsLetter(ch))
                {
                    ch = char.ToUpper(ch);
                }
                else if (!shift && char.IsLetter(ch))
                {
                    ch = char.ToLower(ch);
                }
                // Process the character directly - this will trigger HandleCharacter
                ProcessInput(System.Text.Encoding.UTF8.GetBytes(new[] { ch }));
                OnInvalidated(); // Ensure UI is updated
                return;
            }

            string? sequence = null;

            // Check if it's a TDV 2115 control code (when in 2115 compatibility mode)
            if (CompatibilityHandler.Is2115CompatibilityMode && _keyboardMapper.IsTDV2115ControlCode(keyName))
            {
                sequence = _keyboardMapper.GetTDV2115ControlCode(keyName);
            }
            else
            {
                // Use standard TDV key mapping
                sequence = _keyboardMapper.MapKey(keyName, shift, ctrl, alt);
            }

            if (sequence != null)
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(sequence);
                ProcessInput(bytes);
                OnInvalidated(); // Ensure UI is updated
            }
        }

        /// <summary>
        /// Handle TDV PUSH key press (programmable keys)
        /// </summary>
        public void HandlePushKeyPress(int pushKeyNumber, bool shifted = false)
        {
            var sequence = _keyboardMapper.GetTDVPushKeySequence(pushKeyNumber, shifted);
            if (sequence != null)
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(sequence);
                ProcessInput(bytes);
            }
        }

        /// <summary>
        /// Handle TDV soft key press
        /// </summary>
        public void HandleSoftKeyPress(int softKeyNumber)
        {
            var sequence = _keyboardMapper.GetTDVSoftKeySequence(softKeyNumber);
            if (sequence != null)
            {
                var bytes = System.Text.Encoding.UTF8.GetBytes(sequence);
                ProcessInput(bytes);
            }
        }

        /// <summary>
        /// Check if a key is supported
        /// </summary>
        public bool IsKeySupported(string keyName)
        {
            return _keyboardMapper.IsKeySupported(keyName);
        }

        /// <summary>
        /// Check if a key is a TDV 2115 control code
        /// </summary>
        public bool IsTDV2115ControlCode(string keyName)
        {
            return _keyboardMapper.IsTDV2115ControlCode(keyName);
        }

        #endregion
    }

    /// <summary>
    /// Wrapper class for TDVCharacterSets to provide test compatibility
    /// </summary>
    public class TDVCharacterSetsWrapper
    {
        public void SetCharacterSet(int set, TDVCharacterSets.TDVCharacterSetType type)
        {
            // TODO: Implement character set switching
        }

        public void SetCurrentSet(int set)
        {
            // TODO: Implement current set switching
        }

        public int GetCurrentSet()
        {
            return 0; // TODO: Return actual current set
        }
    }
}
