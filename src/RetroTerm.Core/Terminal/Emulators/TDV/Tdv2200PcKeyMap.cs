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
    /// One PC key of the shared TDV 2200 spec's PC key map: the PC key and modifiers, and the 4580 key it presses.
    /// </summary>
    internal readonly struct Tdv2200PcKey
    {
        /// <summary>
        /// The PC key, as a Windows virtual-key code.
        /// </summary>
        public readonly int VirtualKeyCode;

        /// <summary>
        /// The PC modifiers held with it.
        /// </summary>
        public readonly KeyModifiers Modifiers;

        /// <summary>
        /// The 4580 key position it presses.
        /// </summary>
        public readonly string Position;

        /// <summary>
        /// True when the 4580 key is pressed with its Ctrl held.
        /// </summary>
        public readonly bool WithCtrl;

        /// <summary>
        /// Makes one entry.
        /// </summary>
        /// <param name="virtualKeyCode">
        /// The PC key.
        /// </param>
        /// <param name="modifiers">
        /// The PC modifiers.
        /// </param>
        /// <param name="position">
        /// The 4580 key position.
        /// </param>
        /// <param name="withCtrl">
        /// True when the 4580 key is pressed with Ctrl.
        /// </param>
        public Tdv2200PcKey(int virtualKeyCode, KeyModifiers modifiers, string position, bool withCtrl)
        {
            VirtualKeyCode = virtualKeyCode;
            Modifiers = modifiers;
            Position = position;
            WithCtrl = withCtrl;
        }
    }

    /// <summary>
    /// The shared TDV 2200 spec's PC key map, made from pc-keymap.json.
    /// </summary>
    /// <remarks>
    /// Generated from <c>src\tests\RetroTerm.Tests\TDV\Spec\pc-keymap.json</c>, spec version 1.1.0. Do not edit by
    /// hand: change the spec and generate again. Ronny decided on 7 December 2026 that RetroTerm's default PC
    /// keys follow this map (docs\PLAN.md T1c). The spec's rule: PC Shift and Ctrl are the 4580's Shift and
    /// Ctrl on every mapped key; Alt is used only by the Alt+letter keys. The PC key names of the spec are
    /// turned into Windows virtual-key codes here; the Nordic keys use the Norwegian layout's codes.
    /// </remarks>
    internal static class Tdv2200PcKeyMap
    {
        /// <summary>
        /// Every entry of the map, in the spec's order.
        /// </summary>
        internal static readonly Tdv2200PcKey[] Keys =
        {
            new Tdv2200PcKey(8, KeyModifiers.None, "E14", false), // Back -> Del (owner, 11 December 2026: B47 is the left arrow; PC Backspace is DEL, E14)
            new Tdv2200PcKey(9, KeyModifiers.None, "A49", false), // Tab -> TABRight (retrocore+nd-120)
            new Tdv2200PcKey(13, KeyModifiers.None, "C13", false), // Return/Enter -> CartridgeReturn (retrocore+nd-120)
            new Tdv2200PcKey(19, KeyModifiers.None, "G14", false), // Pause -> LOKAL (retrocore)
            new Tdv2200PcKey(27, KeyModifiers.None, "G0", false), // Escape -> ESC (retrocore+nd-120)
            new Tdv2200PcKey(32, KeyModifiers.None, "A5", false), // Space -> Space (retrocore)
            new Tdv2200PcKey(33, KeyModifiers.None, "D47", false), // PageUp/Prior -> RollUp RollLeft (retrocore)
            new Tdv2200PcKey(34, KeyModifiers.None, "D49", false), // PageDown/Next -> RollDown RollRight (retrocore)
            new Tdv2200PcKey(35, KeyModifiers.None, "G54", false), // End -> SLUTT [BREAK] (retrocore+nd-120)
            new Tdv2200PcKey(36, KeyModifiers.None, "B48", false), // Home -> Home (retrocore+nd-120)
            new Tdv2200PcKey(37, KeyModifiers.None, "B47", false), // Left -> Left (retrocore+nd-120)
            new Tdv2200PcKey(38, KeyModifiers.None, "C48", false), // Up -> Up (retrocore+nd-120)
            new Tdv2200PcKey(39, KeyModifiers.None, "B49", false), // Right -> Right (retrocore+nd-120)
            new Tdv2200PcKey(40, KeyModifiers.None, "A48", false), // Down -> Down (retrocore+nd-120)
            new Tdv2200PcKey(46, KeyModifiers.None, "E14", false), // Delete -> Del (retrocore+nd-120)
            new Tdv2200PcKey(48, KeyModifiers.None, "E10", false), // D0 -> 0 = (retrocore)
            new Tdv2200PcKey(49, KeyModifiers.None, "E1", false), // D1 -> 1 ! (retrocore)
            new Tdv2200PcKey(50, KeyModifiers.None, "E2", false), // D2 -> 2 " (retrocore)
            new Tdv2200PcKey(51, KeyModifiers.None, "E3", false), // D3 -> 3 # (retrocore)
            new Tdv2200PcKey(52, KeyModifiers.None, "E4", false), // D4 -> 4 $ (retrocore)
            new Tdv2200PcKey(53, KeyModifiers.None, "E5", false), // D5 -> 5 % (retrocore)
            new Tdv2200PcKey(54, KeyModifiers.None, "E6", false), // D6 -> 6 & (retrocore)
            new Tdv2200PcKey(55, KeyModifiers.None, "E7", false), // D7 -> 7 / (retrocore)
            new Tdv2200PcKey(56, KeyModifiers.None, "E8", false), // D8 -> 8 ( (retrocore)
            new Tdv2200PcKey(57, KeyModifiers.None, "E9", false), // D9 -> 9 ) (retrocore)
            new Tdv2200PcKey(65, KeyModifiers.None, "C1", false), // A -> A (retrocore)
            new Tdv2200PcKey(66, KeyModifiers.None, "B5", false), // B -> B (retrocore)
            new Tdv2200PcKey(67, KeyModifiers.None, "B3", false), // C -> C (retrocore)
            new Tdv2200PcKey(68, KeyModifiers.None, "C3", false), // D -> D (retrocore)
            new Tdv2200PcKey(69, KeyModifiers.None, "D3", false), // E -> E (retrocore)
            new Tdv2200PcKey(70, KeyModifiers.None, "C4", false), // F -> F (retrocore)
            new Tdv2200PcKey(71, KeyModifiers.None, "C5", false), // G -> G (retrocore)
            new Tdv2200PcKey(72, KeyModifiers.None, "C6", false), // H -> H (retrocore)
            new Tdv2200PcKey(73, KeyModifiers.None, "D8", false), // I -> I (retrocore)
            new Tdv2200PcKey(74, KeyModifiers.None, "C7", false), // J -> J (retrocore)
            new Tdv2200PcKey(75, KeyModifiers.None, "C8", false), // K -> K (retrocore)
            new Tdv2200PcKey(76, KeyModifiers.None, "C9", false), // L -> L (retrocore)
            new Tdv2200PcKey(77, KeyModifiers.None, "B7", false), // M -> M (retrocore)
            new Tdv2200PcKey(78, KeyModifiers.None, "B6", false), // N -> N (retrocore)
            new Tdv2200PcKey(79, KeyModifiers.None, "D9", false), // O -> O (retrocore)
            new Tdv2200PcKey(80, KeyModifiers.None, "D10", false), // P -> P (retrocore)
            new Tdv2200PcKey(81, KeyModifiers.None, "D1", false), // Q -> Q (retrocore)
            new Tdv2200PcKey(82, KeyModifiers.None, "D4", false), // R -> R (retrocore)
            new Tdv2200PcKey(83, KeyModifiers.None, "C2", false), // S -> S (retrocore)
            new Tdv2200PcKey(84, KeyModifiers.None, "D5", false), // T -> T (retrocore)
            new Tdv2200PcKey(85, KeyModifiers.None, "D7", false), // U -> U (retrocore)
            new Tdv2200PcKey(86, KeyModifiers.None, "B4", false), // V -> V (retrocore)
            new Tdv2200PcKey(87, KeyModifiers.None, "D2", false), // W -> W (retrocore)
            new Tdv2200PcKey(88, KeyModifiers.None, "B2", false), // X -> X (retrocore)
            new Tdv2200PcKey(89, KeyModifiers.None, "D6", false), // Y -> Y (retrocore)
            new Tdv2200PcKey(90, KeyModifiers.None, "B1", false), // Z -> Z (retrocore)
            new Tdv2200PcKey(96, KeyModifiers.None, "A51", false), // NumPad0 -> 0 (np) (retrocore)
            new Tdv2200PcKey(97, KeyModifiers.None, "B51", false), // NumPad1 -> 1 (np) (retrocore)
            new Tdv2200PcKey(98, KeyModifiers.None, "B52", false), // NumPad2 -> 2 (np) (retrocore)
            new Tdv2200PcKey(99, KeyModifiers.None, "B53", false), // NumPad3 -> 3 (np) (retrocore)
            new Tdv2200PcKey(100, KeyModifiers.None, "C51", false), // NumPad4 -> 4 (np) (retrocore)
            new Tdv2200PcKey(101, KeyModifiers.None, "C52", false), // NumPad5 -> 5 (np) (retrocore)
            new Tdv2200PcKey(102, KeyModifiers.None, "C53", false), // NumPad6 -> 6 (np) (retrocore)
            new Tdv2200PcKey(103, KeyModifiers.None, "D51", false), // NumPad7 -> 7 (np) (retrocore)
            new Tdv2200PcKey(104, KeyModifiers.None, "D52", false), // NumPad8 -> 8 (np) (retrocore)
            new Tdv2200PcKey(105, KeyModifiers.None, "D53", false), // NumPad9 -> 9 (np) (retrocore)
            new Tdv2200PcKey(109, KeyModifiers.None, "C54", false), // Subtract -> - (np) (retrocore)
            new Tdv2200PcKey(110, KeyModifiers.None, "A53", false), // Decimal -> . (np) (retrocore)
            new Tdv2200PcKey(112, KeyModifiers.None, "G1", false), // F1 -> P1 (retrocore)
            new Tdv2200PcKey(113, KeyModifiers.None, "G2", false), // F2 -> P2 (retrocore)
            new Tdv2200PcKey(114, KeyModifiers.None, "G3", false), // F3 -> P3 (retrocore)
            new Tdv2200PcKey(115, KeyModifiers.None, "G4", false), // F4 -> P4 (retrocore)
            new Tdv2200PcKey(116, KeyModifiers.None, "G5", false), // F5 -> P5 (retrocore)
            new Tdv2200PcKey(117, KeyModifiers.None, "G6", false), // F6 -> P6 (retrocore)
            new Tdv2200PcKey(118, KeyModifiers.None, "G7", false), // F7 -> P7 (retrocore)
            new Tdv2200PcKey(119, KeyModifiers.None, "G8", false), // F8 -> P8 (retrocore)
            new Tdv2200PcKey(122, KeyModifiers.None, "G53", false), // F11 -> HJELP [MODE] (retrocore)
            new Tdv2200PcKey(123, KeyModifiers.None, "G54", false), // F12 -> SLUTT [BREAK] (retrocore)
            new Tdv2200PcKey(187, KeyModifiers.None, "E11", false), // OemPlus -> + ? (retrocore)
            new Tdv2200PcKey(188, KeyModifiers.None, "B8", false), // OemComma -> , ; (retrocore)
            new Tdv2200PcKey(189, KeyModifiers.None, "B10", false), // OemMinus -> - _ (retrocore)
            new Tdv2200PcKey(190, KeyModifiers.None, "B9", false), // OemPeriod -> . : (retrocore)
            new Tdv2200PcKey(221, KeyModifiers.None, "D11", false), // NordicAA -> Å (retrocore)
            new Tdv2200PcKey(222, KeyModifiers.None, "C11", false), // NordicAE -> Æ (retrocore)
            new Tdv2200PcKey(192, KeyModifiers.None, "C10", false), // NordicOE -> Ø (retrocore)
            new Tdv2200PcKey(186, KeyModifiers.None, "D12", false), // NordicDiaeresis -> ^ ~ (retrocore)
            new Tdv2200PcKey(191, KeyModifiers.None, "C12", false), // NordicAposAsterisk -> ' * (retrocore)
            new Tdv2200PcKey(220, KeyModifiers.None, "E12", false), // NordicPipeSection -> @ ` (retrocore)
            new Tdv2200PcKey(226, KeyModifiers.None, "B0", false), // NordicLessGreater -> < > (retrocore)
            new Tdv2200PcKey(20, KeyModifiers.None, "E0", false), // CapsLock -> CAPS (retrocore)
            new Tdv2200PcKey(145, KeyModifiers.None, "C0", false), // Scroll -> LOCK (retrocore)
            new Tdv2200PcKey(122, KeyModifiers.Ctrl, "G53", true), // Ctrl+F11 -> HJELP [MODE] (retrocore)
            new Tdv2200PcKey(9, KeyModifiers.Ctrl, "F47", false), // Ctrl+Tab -> TAB+ TAB- (retrocore+nd-120)
            new Tdv2200PcKey(120, KeyModifiers.None, "G53", false), // F9 -> HJELP [MODE] (nd-120)
            new Tdv2200PcKey(121, KeyModifiers.None, "G51", false), // F10 -> FUNK [STOP PRINT] (nd-120)
            new Tdv2200PcKey(91, KeyModifiers.None, "G51", false), // LWin -> FUNK [STOP PRINT] (nd-120)
            new Tdv2200PcKey(45, KeyModifiers.None, "D99", false), // Insert -> EKSP INNS (nd-120)
            new Tdv2200PcKey(83, KeyModifiers.Alt, "G47", false), // Alt+S -> STRYK (nd-120)
            new Tdv2200PcKey(65, KeyModifiers.Alt, "D48", false), // Alt+A -> ANGRE (nd-120)
            new Tdv2200PcKey(77, KeyModifiers.Alt, "G9", false), // Alt+M -> MERK (nd-120)
            new Tdv2200PcKey(70, KeyModifiers.Alt, "G10", false), // Alt+F -> FELT (nd-120)
            new Tdv2200PcKey(86, KeyModifiers.Alt, "G11", false), // Alt+V -> AVSN (nd-120)
            new Tdv2200PcKey(78, KeyModifiers.Alt, "G12", false), // Alt+N -> SETN (nd-120)
            new Tdv2200PcKey(79, KeyModifiers.Alt, "G13", false), // Alt+O -> ORD (nd-120)
            new Tdv2200PcKey(74, KeyModifiers.Alt, "E48", false), // Alt+J -> JUST (nd-120)
            new Tdv2200PcKey(75, KeyModifiers.Alt, "G48", false), // Alt+K -> KOPI (nd-120)
            new Tdv2200PcKey(89, KeyModifiers.Alt, "G49", false), // Alt+Y -> FLYTT (nd-120)
            new Tdv2200PcKey(80, KeyModifiers.Alt, "G52", false), // Alt+P -> SKRIV [START PRINT] (nd-120)
            new Tdv2200PcKey(85, KeyModifiers.Alt, "G51", false), // Alt+U -> FUNK [STOP PRINT] (nd-120)
            new Tdv2200PcKey(72, KeyModifiers.Alt, "G53", false), // Alt+H -> HJELP [MODE] (nd-120)
            new Tdv2200PcKey(88, KeyModifiers.Alt, "G54", false), // Alt+X -> SLUTT [BREAK] (nd-120)
            new Tdv2200PcKey(73, KeyModifiers.Alt, "D99", false), // Alt+I -> EKSP INNS (nd-120)
            new Tdv2200PcKey(84, KeyModifiers.Alt, "A49", false), // Alt+T -> TABRight (nd-120)
            new Tdv2200PcKey(82, KeyModifiers.Alt, "A47", false), // Alt+R -> TABLeft (nd-120)
            new Tdv2200PcKey(71, KeyModifiers.Alt, "C49", false), // Alt+G -> FieldRight (nd-120)
            new Tdv2200PcKey(68, KeyModifiers.Alt, "C47", false), // Alt+D -> FieldLeft (nd-120)
            new Tdv2200PcKey(69, KeyModifiers.Alt, "E13", false), // Alt+E -> NewParagraph (nd-120)
            new Tdv2200PcKey(66, KeyModifiers.Alt, "E47", false), // Alt+B -> << >> (nd-120)
            new Tdv2200PcKey(67, KeyModifiers.Alt, "E49", false), // Alt+C -> <> >< (nd-120)
            new Tdv2200PcKey(87, KeyModifiers.Alt, "F48", false), // Alt+W -> (... ...) (nd-120)
            new Tdv2200PcKey(81, KeyModifiers.Alt, "F49", false), // Alt+Q -> /aaa aaa (nd-120)
            new Tdv2200PcKey(90, KeyModifiers.Alt, "C99", false), // Alt+Z -> Squiggle (nd-120)
        };
    }
}
