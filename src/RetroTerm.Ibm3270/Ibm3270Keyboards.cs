//
// SPDX-License-Identifier: MIT
// Copyright (c) 1985-2026 Ronny Hansen
// RetroCore Labs — https://github.com/RetroCoreLabs/RetroTerm
// RetroTerm — Connecting today's machines to yesterday's systems
//

using System.Collections.Generic;

using RetroTerm.Core.Terminal.Input.Keyboards;

namespace RetroTerm.Ibm3270
{
    /// <summary>
    /// The IBM on-screen keyboards: the three IBM 3278 keyboards of GA27-2890-4 page 3-5 (the
    /// Typewriter keyboard, Figure 3-2; the Data Entry keyboard, Figure 3-3; the Data Entry
    /// Keypunch Layout keyboard, Figure 3-4), and the 3270 PC style 122-key KB 3270 Plus "Native"
    /// layout.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Ronny, 22 November 2026, asked for the 3278 and the 3270 PC keyboards; on 28 November 2026
    /// he compared them beside IBM's figure and the photos and asked for the Data Entry keyboards
    /// too ("histocial fun to have, yes"). The 3278 key positions are measured off Figure 3-2 to
    /// 3-4 rendered at 600 dpi (one letter key is the unit); the figure gives no dimensions, so
    /// widths are rounded to quarter units. The symbols on the keys and what each key does are
    /// from the key descriptions that follow, pages 3-6 to 3-39.
    /// </para>
    /// <para>
    /// The KB 3270 Plus follows Ronny's photo (docs\spec\IBM3270\Keyboard\
    /// kb3270plus-native-photo-1.png) where it and the seasip drawing (kb3270_keytops.png)
    /// differ: the photo is the real keyboard.
    /// </para>
    /// </remarks>
    public static class Ibm3270Keyboards
    {
        /// <summary>
        /// The IBM 3278 87-key Typewriter keyboard (Figure 3-2).
        /// </summary>
        public static KeyboardDescription Ibm3278 { get; } = Build3278();

        /// <summary>
        /// The IBM 3278 Data Entry keyboard (Figure 3-3).
        /// </summary>
        public static KeyboardDescription Ibm3278DataEntry { get; } = Build3278DataEntry(keypunch: false);

        /// <summary>
        /// The IBM 3278 Data Entry Keypunch Layout keyboard (Figure 3-4).
        /// </summary>
        public static KeyboardDescription Ibm3278DataEntryKeypunch { get; } = Build3278DataEntry(keypunch: true);

        /// <summary>
        /// The KB 3270 Plus 122-key keyboard, Native layout.
        /// </summary>
        public static KeyboardDescription Kb3270Plus { get; } = BuildKb3270Plus();

        /// <summary>
        /// All of them, the 3278 Typewriter keyboard first.
        /// </summary>
        public static IReadOnlyList<KeyboardDescription> All { get; } = new[] { Ibm3278, Kb3270Plus, Ibm3278DataEntry, Ibm3278DataEntryKeypunch };

        /// <summary>
        /// The keyboard with this id, or null.
        /// </summary>
        /// <param name="id">
        /// IBM3278, IBM3278DE, IBM3278DEKP or KB3270PLUS.
        /// </param>
        /// <returns>
        /// The keyboard, or null.
        /// </returns>
        public static KeyboardDescription? Find(string id)
        {
            for (int i = 0; i < All.Count; i++)
            {
                if (All[i].Id == id)
                {
                    return All[i];
                }
            }

            return null;
        }

        private static KeyCap Attn(double x, double y, double w, string legend, string press)
        {
            return new KeyCap(x, y, w, legend) { Role = KeyRole.Attention, Press = press };
        }

        private static KeyCap Edit(double x, double y, double w, string legend, string press)
        {
            return new KeyCap(x, y, w, legend) { Role = KeyRole.Edit, Press = press };
        }

        private static KeyCap Blank(double x, double y, double w, string legend)
        {
            return new KeyCap(x, y, w, legend) { Role = KeyRole.Blank };
        }

        private static KeyCap Mod(double x, double y, double w, string legend, KeyLatch latch)
        {
            return new KeyCap(x, y, w, legend) { Role = KeyRole.Modifier, Latch = latch };
        }

        // A letter: the cap shows the capital, unshifted types lower case, Shift types the capital.
        private static KeyCap Letter(double x, double y, char letter)
        {
            return new KeyCap(x, y, 1, letter.ToString())
            {
                Types = char.ToLowerInvariant(letter).ToString(),
                ShiftTypes = letter.ToString(),
            };
        }

        // A two-character key: the shifted character on top, the plain one below.
        private static KeyCap Pair(double x, double y, string plain, string shifted)
        {
            // A key whose shifted character is the same (the number pad, the 3278 comma and period)
            // carries one legend, not the same glyph twice.
            return new KeyCap(x, y, 1, plain)
            {
                TopLegend = shifted == plain ? null : shifted,
                Types = plain,
                ShiftTypes = shifted,
            };
        }

        private static void Letters(List<KeyCap> keys, double x, double y, string letters)
        {
            for (int i = 0; i < letters.Length; i++)
            {
                keys.Add(Letter(x + i, y, letters[i]));
            }
        }

        // The 3278 left block, 2 wide, rows 0-3, the same on all three keyboards (Figures 3-2 to
        // 3-4). Front legend = the ALT function.
        private static void LeftBlock3278(List<KeyCap> k)
        {
            k.Add(new KeyCap(0, 0, 1, "ATTN") { Role = KeyRole.Attention, Press = "ATTN", FrontLegend = "SYS REQ", AltPress = "SYSREQ" });
            k.Add(new KeyCap(1, 0, 1, "CURSR SEL") { Role = KeyRole.Edit, Press = "CURSORSELECT", FrontLegend = "CLEAR", AltPress = "CLEAR" });
            k.Add(Blank(0, 1, 1, string.Empty));
            k.Add(new KeyCap(1, 1, 1, string.Empty) { Role = KeyRole.Blank, FrontLegend = "ERASE INPUT", AltPress = "ERASEINPUT" });

            // CURSR BLINK / ALT CURSR (GA27-2890-4 p. 3-36): pressed alone it starts or stops the
            // cursor blinking; with ALT held it switches between the normal (underline) and the
            // alternate (reverse image) cursor. Local keys: nothing goes to the host.
            k.Add(new KeyCap(0, 2, 1, "CURSR BLINK") { Role = KeyRole.Edit, Press = "CURSORBLINK", FrontLegend = "ALT CURSR", AltPress = "ALTCURSOR" });
            k.Add(Edit(1, 2, 1, "ERASE EOF", "ERASEEOF"));

            // The Print key and the Click key carry SYMBOLS, not words, in Figure 3-2 (Ronny,
            // 28 November 2026: "Print" and "Click" are not on the original keys). The manual names
            // them "Print (two boxes joined)" (p. 3-37) and "Click (box with a triangle)" (p. 3-39);
            // IDENT and TEST are their ALT functions. No printer or clicker in RetroTerm, so blank.
            k.Add(new KeyCap(0, 3, 1, "PRINT") { Role = KeyRole.Blank, Symbol = KeySymbol.Print, FrontLegend = "IDENT" });
            k.Add(new KeyCap(1, 3, 1, "CLICK") { Role = KeyRole.Blank, Symbol = KeySymbol.Click, FrontLegend = "TEST" });
        }

        // The 3278 cursor block under the top pair, rows 1-3 (Figures 3-2 to 3-4): Insert Mode and
        // Delete with their symbols (p. 3-32, 3-33), the four arrows with double-speed left and
        // right as ALT functions. RetroTerm has no double-speed move, so those have no AltPress.
        private static void CursorBlock3278(List<KeyCap> k, double c)
        {
            k.Add(new KeyCap(c, 1, 1, "INS") { Role = KeyRole.Edit, Press = "INSERT", Symbol = KeySymbol.Insert });
            k.Add(new KeyCap(c + 1, 1, 1, "DEL") { Role = KeyRole.Edit, Press = "DELETE", Symbol = KeySymbol.Delete });
            k.Add(Edit(c, 2, 1, "↑", "UP"));
            k.Add(Edit(c + 1, 2, 1, "↓", "DOWN"));
            k.Add(new KeyCap(c, 3, 1, "←") { Role = KeyRole.Edit, Press = "LEFT", FrontLegend = "⇇", FrontSymbol = KeySymbol.DoubleSpeedLeft, BlueFront = true });
            k.Add(new KeyCap(c + 1, 3, 1, "→") { Role = KeyRole.Edit, Press = "RIGHT", FrontLegend = "⇉", FrontSymbol = KeySymbol.DoubleSpeedRight, BlueFront = true });
        }

        // Back Tab with Home on its front: the key above New Line (Figure 3-2, an arrow to a bar
        // and a small square). Until 28 November 2026 this was drawn as a second New Line with
        // HOME, from KEYBOARD.md's NOT VERIFIED reading; p. 3-29 and 3-30 settle it: Back Tab,
        // and Home (the square) with ALT.
        private static KeyCap BackTab(double x, double y, double w)
        {
            return new KeyCap(x, y, w, "BACK TAB")
            {
                Role = KeyRole.Edit,
                Press = "BACKTAB",
                Symbol = KeySymbol.BackTab,
                FrontSymbol = KeySymbol.Home,
                AltPress = "HOME",
            };
        }

        private static KeyCap Tab(double x, double y, double w)
        {
            return new KeyCap(x, y, w, "TAB") { Role = KeyRole.Edit, Press = "TAB", Symbol = KeySymbol.Tab };
        }

        private static KeyCap NewLine(double x, double y, double w)
        {
            // Spans two rows in all three figures.
            return new KeyCap(x, y, w, "NEW LINE") { Role = KeyRole.Edit, Press = "NEWLINE", Symbol = KeySymbol.NewLine, Height = 2 };
        }

        private static KeyCap Lock(double x, double y, double w)
        {
            // A padlock in the figure, no word (p. 3-8 names it "Lock" with the padlock).
            return new KeyCap(x, y, w, "LOCK") { Role = KeyRole.Modifier, Latch = KeyLatch.Lock, Symbol = KeySymbol.Padlock };
        }

        private static KeyCap Shift(double x, double y, double w)
        {
            return new KeyCap(x, y, w, "SHIFT") { Role = KeyRole.Modifier, Latch = KeyLatch.Shift, Symbol = KeySymbol.Shift };
        }

        // Letter key of the Data Entry keyboards: the letter below, the numeric-mode character on
        // top. "All alphabetic characters are always displayed as capital letters" (p. 3-20), so
        // both cases are not offered: Alphabetic Mode types the capital, Numeric Mode the top.
        private static KeyCap DataLetter(double x, double y, char letter, string? numeric)
        {
            return new KeyCap(x, y, 1, letter.ToString())
            {
                TopLegend = numeric,
                Types = letter.ToString(),
                ShiftTypes = numeric ?? letter.ToString(),
            };
        }

        private static KeyboardDescription Build3278()
        {
            var k = new List<KeyCap>(90);
            LeftBlock3278(k);

            const double M = 2.25; // main block left edge

            // Row 0: the digit row. ALT + 1 ... = gives PF1-PF12 (GA27-2890-4 page 3-9).
            k.Add(Pair(M, 0, "`", "~"));
            string digits = "1234567890-=";
            string shifted = "|@#$%¬&*()_+";
            for (int i = 0; i < 12; i++)
            {
                KeyCap key = Pair(M + 1 + i, 0, digits[i].ToString(), shifted[i].ToString());
                key.FrontLegend = "PF" + (i + 1);
                key.AltPress = "PF" + (i + 1);
                k.Add(key);
            }

            k.Add(Edit(M + 13, 0, 1.5, "←", "BACKSPACE"));

            // Row 1: Tab, the letters, then Back Tab (Home with ALT) above New Line.
            k.Add(Tab(M, 1, 1.5));
            Letters(k, M + 1.5, 1, "QWERTYUIOP");
            k.Add(Pair(M + 11.5, 1, "¢", "!"));
            k.Add(Pair(M + 12.5, 1, "\\", "¦"));
            k.Add(BackTab(M + 13.5, 1, 1));

            // Row 2. Lock is shift until a Shift key is pressed (p. 3-8). New Line spans rows 2-3
            // at the right (Figure 3-2), which is why the right Shift below is narrower.
            k.Add(Lock(M, 2, 1.75));
            Letters(k, M + 1.75, 2, "ASDFGHJKL");
            k.Add(Pair(M + 10.75, 2, ";", ":"));
            k.Add(Pair(M + 11.75, 2, "'", "\""));
            k.Add(Pair(M + 12.75, 2, "{", "}"));
            k.Add(NewLine(M + 13.75, 2, 0.75));

            // Row 3.
            k.Add(Shift(M, 3, 1.25));
            k.Add(Pair(M + 1.25, 3, "<", ">"));
            Letters(k, M + 2.25, 3, "ZXCVBNM");
            k.Add(Pair(M + 9.25, 3, ",", ","));
            k.Add(Pair(M + 10.25, 3, ".", "."));
            k.Add(Pair(M + 11.25, 3, "/", "?"));
            k.Add(Shift(M + 12.25, 3, 1.5));

            // Row 4: RESET / DEV CNCL, space bar, ALT, ENTER.
            AddBottomRow(k, M, "RESET", "RESET", "ENTER", null);

            // Middle block, 2 wide.
            const double C = M + 14.75;
            k.Add(new KeyCap(C, 0, 1, "DUP") { Role = KeyRole.Edit, Press = "DUP", FrontLegend = "PA1", AltPress = "PA1" });
            k.Add(new KeyCap(C + 1, 0, 1, "FIELD MARK") { Role = KeyRole.Edit, Press = "FIELDMARK", FrontLegend = "PA2", AltPress = "PA2" });
            CursorBlock3278(k, C);

            // Right block, PF13-PF24, 3 wide (the 87-key keyboard only).
            const double P = C + 2.25;
            for (int i = 0; i < 12; i++)
            {
                k.Add(Attn(P + (i % 3), i / 3, 1, "PF" + (13 + i), "PF" + (13 + i)));
            }

            Colour3278(k, keypunch: false);
            return new KeyboardDescription("IBM3278", "IBM 3278 Typewriter (87 keys)", "IBM", k);
        }

        // Row 4 of every 3278: the stepped left key (RESET, or PF10 on the Keypunch Layout) with
        // DEV CNCL on its front, the space bar, ALT, and the stepped right key (ENTER, or New Line
        // on the Keypunch Layout).
        private static void AddBottomRow(List<KeyCap> k, double m, string leftLegend, string leftPress, string rightLegend, KeySymbol? rightSymbol)
        {
            k.Add(new KeyCap(m + 0.25, 4, 2.25, leftLegend)
            {
                Role = leftPress == "RESET" ? KeyRole.Edit : KeyRole.Attention,
                Press = leftPress,
                FrontLegend = "DEV CNCL",
            });
            k.Add(new KeyCap(m + 2.5, 4, 8.75, string.Empty) { Types = " " });
            k.Add(Mod(m + 11.25, 4, 0.75, "ALT", KeyLatch.Alt));
            if (rightSymbol is KeySymbol symbol)
            {
                k.Add(new KeyCap(m + 12, 4, 2.25, rightLegend) { Role = KeyRole.Edit, Press = "NEWLINE", Symbol = symbol });
            }
            else
            {
                k.Add(Attn(m + 12, 4, 2.25, rightLegend, "ENTER"));
            }
        }

        // The 3278 key colours (GA27-2890-4, checked 28 November 2026): the character keys are
        // WHITE and all other keys CHARCOAL, with white legends on the charcoal. Blue is only
        // lettering: the numbers printed on the Keypunch Layout letter keys (Figure 3-4) and the
        // double-speed cursor arrows (set in CursorBlock3278). Until then these keyboards took the
        // seasip scancode-group colours, which made the PF, PA and Enter keys blue bodies - wrong.
        // A character key is one that types: KeyRole.Character, which includes the space bar.
        private static void Colour3278(List<KeyCap> k, bool keypunch)
        {
            for (int i = 0; i < k.Count; i++)
            {
                KeyCap cap = k[i];
                cap.Face = cap.Role == KeyRole.Character ? KeyFace.White : KeyFace.Charcoal;

                // The keypunch numbers: the digit over a letter, comma, period or slash.
                if (keypunch && cap.TopLegend != null && cap.TopLegend.Length == 1 && char.IsDigit(cap.TopLegend[0]))
                {
                    cap.BlueTopLegend = true;
                }
            }
        }

        // The two Data Entry keyboards (Figures 3-3 and 3-4). "Both types ... contain the same
        // keys. Some of the keys are at different locations; however, the functions performed are
        // identical" (p. 3-17). Numeric Shift and Numeric Lock put the keyboard into Numeric Mode,
        // which types the TOP character of a key (p. 3-18) - the same thing Shift and Lock do on
        // this on-screen keyboard, so they latch Shift and Lock. SKIP does what Tab does (p. 3-28).
        private static KeyboardDescription Build3278DataEntry(bool keypunch)
        {
            var k = new List<KeyCap>(80);
            LeftBlock3278(k);
            const double M = 2.25;

            // Row 0.
            k.Add(Attn(M, 0, 1, "PA3", "PA3"));
            k.Add(Attn(M + 1, 0, 1, "PF1", "PF1"));
            k.Add(Pair(M + 2, 0, "@", "#"));
            k.Add(Pair(M + 3, 0, "%", ","));
            k.Add(Pair(M + 4, 0, "*", "$"));
            k.Add(Pair(M + 5, 0, "<", "."));
            k.Add(Edit(M + 6, 0, 1, "FIELD MARK", "FIELDMARK"));
            k.Add(Edit(M + 7, 0, 1, "DUP", "DUP"));
            k.Add(Pair(M + 8, 0, "-", "_"));
            k.Add(Pair(M + 9, 0, "/", "0"));
            if (keypunch)
            {
                k.Add(Edit(M + 10, 0, 1, "RESET", "RESET"));
                k.Add(Attn(M + 11, 0, 1, "PF2", "PF2"));
                k.Add(Attn(M + 12, 0, 1, "PF3", "PF3"));
                k.Add(Attn(M + 13, 0, 1.5, "PF4", "PF4"));
            }
            else
            {
                k.Add(Attn(M + 10, 0, 1, "PF2", "PF2"));
                k.Add(Attn(M + 11, 0, 1, "PF3", "PF3"));
                k.Add(Attn(M + 12, 0, 1, "PF4", "PF4"));
                k.Add(Edit(M + 13, 0, 1.5, "←", "BACKSPACE"));
            }

            // Row 1: the numeric-mode characters over Q-P are the keypunch digits and symbols.
            k.Add(Tab(M, 1, 1.5));
            string row1 = "QWERTYUIOP";
            string[] row1Top = { "+", "-", ")", "¢", "\\", "|", "1", "2", "3", "&" };
            for (int i = 0; i < row1.Length; i++)
            {
                k.Add(DataLetter(M + 1.5 + i, 1, row1[i], row1Top[i]));
            }

            if (keypunch)
            {
                k.Add(Attn(M + 11.5, 1, 1, "ENTER", "ENTER"));
                k.Add(Attn(M + 12.5, 1, 1, "PF5", "PF5"));
            }
            else
            {
                k.Add(Attn(M + 11.5, 1, 1, "PF5", "PF5"));
                k.Add(Attn(M + 12.5, 1, 1, "PF6", "PF6"));
            }

            k.Add(BackTab(M + 13.5, 1, 1));

            // Row 2. A has no numeric character (p. 3-20: all but A and Z are dual).
            k.Add(Lock(M, 2, 1.75));
            string row2 = "ASDFGHJKL";
            string?[] row2Top = { null, ">", ":", ";", "¬", "'", "4", "5", "6" };
            for (int i = 0; i < row2.Length; i++)
            {
                k.Add(DataLetter(M + 1.75 + i, 2, row2[i], row2Top[i]));
            }

            k.Add(Edit(M + 10.75, 2, 1, "SKIP", "TAB"));
            if (keypunch)
            {
                k.Add(Attn(M + 11.75, 2, 1, "PF6", "PF6"));
                k.Add(Attn(M + 12.75, 2, 1, "PF7", "PF7"));
                k.Add(new KeyCap(M + 13.75, 2, 0.75, "PF8") { Role = KeyRole.Attention, Press = "PF8", Height = 2 });
            }
            else
            {
                k.Add(Attn(M + 11.75, 2, 1, "PF7", "PF7"));
                k.Add(Attn(M + 12.75, 2, 1, "PF8", "PF8"));
                k.Add(NewLine(M + 13.75, 2, 0.75));
            }

            // Row 3.
            k.Add(Shift(M, 3, 1.25));
            k.Add(Attn(M + 1.25, 3, 1, "PF9", "PF9"));
            string row3 = "ZXCVBNM";
            string?[] row3Top = { null, "?", "\"", "=", "!", "(", "7" };
            for (int i = 0; i < row3.Length; i++)
            {
                k.Add(DataLetter(M + 2.25 + i, 3, row3[i], row3Top[i]));
            }

            k.Add(Pair(M + 9.25, 3, ",", "8"));
            k.Add(Pair(M + 10.25, 3, ".", "9"));
            if (keypunch)
            {
                k.Add(Edit(M + 11.25, 3, 1, "←", "BACKSPACE"));
            }
            else
            {
                k.Add(Attn(M + 11.25, 3, 1, "PF10", "PF10"));
            }

            k.Add(new KeyCap(M + 12.25, 3, 1.5, "NUMERIC SHIFT") { Role = KeyRole.Modifier, Latch = KeyLatch.Shift, Symbol = KeySymbol.NumericShift });

            // Row 4.
            if (keypunch)
            {
                AddBottomRow(k, M, "PF10", "PF10", "NEW LINE", KeySymbol.NewLine);
            }
            else
            {
                AddBottomRow(k, M, "RESET", "RESET", "ENTER", null);
            }

            // Middle block: PA1 and PA2 are keys of their own here (DUP and FIELD MARK moved to the
            // main block), then the same cursor block as the Typewriter keyboard.
            const double C = M + 14.75;
            k.Add(Attn(C, 0, 1, "PA1", "PA1"));
            k.Add(Attn(C + 1, 0, 1, "PA2", "PA2"));
            CursorBlock3278(k, C);

            Colour3278(k, keypunch);
            return keypunch
                ? new KeyboardDescription("IBM3278DEKP", "IBM 3278 Data Entry Keypunch Layout (75 keys)", "IBM", k)
                : new KeyboardDescription("IBM3278DE", "IBM 3278 Data Entry (75 keys)", "IBM", k);
        }

        // The KB 3270 Plus colours from Ronny's photo: off-white typing keys, light grey
        // everything else. The PF keys were left blue on 28 November 2026 (Ronny: "PF keys blue
        // is acceptable"), but the photo (kb3270plus-native-photo-1.png) shows them the same grey
        // as the other function keys, and the 3278 research the same day found blue only as
        // lettering, so they are grey now.
        private static KeyCap White(KeyCap cap)
        {
            cap.Face = KeyFace.White;
            return cap;
        }

        private static KeyCap Grey(KeyCap cap)
        {
            cap.Face = KeyFace.Grey;
            return cap;
        }

        // A number pad key: the digit, and under it (front legend, as printed on the photo) the
        // cursor function it presses while Num Lock is off - or nothing, for PgUp, PgDn and End,
        // which a 3270 has no key for.
        private static KeyCap Pad(double x, double y, double w, string digit, string? under, string? offPress)
        {
            return new KeyCap(x, y, w, digit)
            {
                Types = digit,
                FrontLegend = under,
                IsPadKey = true,
                NumLockOffPress = offPress,
                Face = KeyFace.White,
            };
        }

        private static KeyboardDescription BuildKb3270Plus()
        {
            var k = new List<KeyCap>(125);
            const double M = 2.5;     // main block left edge
            const double R = 2.0;     // first row below the two PF rows

            // PF13-PF24 above PF1-PF12, over the main block (KEYBOARD.md 3.1).
            for (int i = 0; i < 12; i++)
            {
                double x = M + i * 1.25;
                KeyCap upper = Attn(x, 0, 1, "PF" + (13 + i), "PF" + (13 + i));
                upper.Face = KeyFace.Grey;
                k.Add(upper);
                KeyCap lower = Attn(x, 1, 1, "PF" + (1 + i), "PF" + (1 + i));

                // PF1-PF12 only: grey as on the photo unless Preferences choose blue (Ronny,
                // 28 November 2026). PF13-PF24 above them stay grey either way.
                lower.Face = KeyFace.Kb3270PlusPf;
                k.Add(lower);
            }

            // Left block, 2 wide, 5 rows (3.2). The blue second legends are shown as front legends
            // and are NOT wired: KEYBOARD.md 3.2 says it is NOT VERIFIED that a blue legend is reached
            // with Alt, and the photos do not show them at all.
            k.Add(Grey(new KeyCap(0, R, 1, "Help") { Role = KeyRole.Blank, FrontLegend = "SysRq" }));
            k.Add(Grey(new KeyCap(1, R, 1, "Clear") { Role = KeyRole.Attention, Press = "CLEAR", FrontLegend = "Test" }));
            k.Add(Grey(new KeyCap(0, R + 1, 1, "WS Ctrl") { Role = KeyRole.Blank, FrontLegend = "ExSel" }));
            k.Add(Grey(new KeyCap(1, R + 1, 1, "Finish") { Role = KeyRole.Blank, FrontLegend = "Attn" }));
            k.Add(Grey(new KeyCap(0, R + 2, 1, "ChgSc") { Role = KeyRole.Blank, TopLegend = "Jump", FrontLegend = "CrSel" }));
            k.Add(Grey(new KeyCap(1, R + 2, 1, "Erase EOF") { Role = KeyRole.Edit, Press = "ERASEEOF", FrontLegend = "ErInp" }));
            k.Add(Grey(new KeyCap(0, R + 3, 1, "Print") { Role = KeyRole.Blank, TopLegend = "*", FrontLegend = "Ident" }));
            k.Add(Grey(new KeyCap(1, R + 3, 1, "Copy") { Role = KeyRole.Blank, TopLegend = "Auto", FrontLegend = "Pause" }));
            k.Add(Grey(Blank(0, R + 4, 1, "□→□")));
            k.Add(Grey(Blank(1, R + 4, 1, "Ctrl")));

            // Main block (3.3).
            k.Add(White(Pair(M, R, "`", "~")));
            string digits = "1234567890-=";
            string shifted = "!@#$%¬&*()_+";
            for (int i = 0; i < 12; i++)
            {
                k.Add(White(Pair(M + 1 + i, R, digits[i].ToString(), shifted[i].ToString())));
            }

            k.Add(Grey(Edit(M + 13, R, 2, "←", "BACKSPACE")));

            // The first column slants right going down, as on the photo (Ronny, 28 November 2026):
            // 1 at 1, Q at 1.5, A at 1.75, Z at 2.25. Until then Tab was 1.75 wide, which put Q
            // straight above A.
            k.Add(Grey(new KeyCap(M, R + 1, 1.5, "⇥") { Role = KeyRole.Edit, Press = "TAB", ShiftPress = "BACKTAB", TopLegend = "⇤" }));
            for (int i = 0; i < 10; i++)
            {
                k.Add(White(Letter(M + 1.5 + i, R + 1, "QWERTYUIOP"[i])));
            }

            // The key right of P carries four characters on the photo: ! over cent on the left,
            // { over [ on the right. The key right of " carries } over { on the left and } over ]
            // on the right (photo and the seasip drawing agree). What a 3270 PC types for the
            // right-hand pair is not in any source held, so only the left pair is wired.
            KeyCap cent = White(Pair(M + 11.5, R + 1, "¢", "!"));
            cent.TopRightLegend = "{";
            cent.RightLegend = "[";
            k.Add(cent);
            k.Add(White(Pair(M + 12.5, R + 1, "\\", "¦")));

            // The big Return key is an upside-down L on the photo: its top row starts at 13.5 (where
            // the \ key ends), its lower row at 13.75. NOT VERIFIED (3.3) that the KB 3270 Plus
            // means it as New Line; the .ods only names its PC meaning, Return.
            k.Add(Grey(new KeyCap(M + 13.75, R + 1, 1.25, "↵") { Role = KeyRole.Edit, Press = "NEWLINE", Height = 2, TopRowExtendsLeft = 0.25 }));

            // Caps Lock: a padlock over the words, and a lamp on the right (photo).
            k.Add(Grey(new KeyCap(M, R + 2, 1.75, "Caps Lock")
            {
                Role = KeyRole.Modifier,
                Latch = KeyLatch.Lock,
                TopSymbol = KeySymbol.Padlock,
                Indicator = KeyIndicator.CapsLock,
                IndicatorX = 0.9,
                IndicatorY = 0.55,
            }));
            for (int i = 0; i < 9; i++)
            {
                k.Add(White(Letter(M + 1.75 + i, R + 2, "ASDFGHJKL"[i])));
            }

            k.Add(White(Pair(M + 10.75, R + 2, ";", ":")));
            k.Add(White(Pair(M + 11.75, R + 2, "'", "\"")));
            KeyCap brace = White(Pair(M + 12.75, R + 2, "{", "}"));
            brace.TopRightLegend = "}";
            brace.RightLegend = "]";
            k.Add(brace);

            k.Add(Grey(new KeyCap(M, R + 3, 1.25, "Shift") { Role = KeyRole.Modifier, Latch = KeyLatch.Shift, Symbol = KeySymbol.Shift }));
            k.Add(White(Pair(M + 1.25, R + 3, "<", ">")));
            for (int i = 0; i < 7; i++)
            {
                k.Add(White(Letter(M + 2.25 + i, R + 3, "ZXCVBNM"[i])));
            }

            k.Add(White(Pair(M + 9.25, R + 3, ",", "<")));
            k.Add(White(Pair(M + 10.25, R + 3, ".", ">")));
            k.Add(White(Pair(M + 11.25, R + 3, "/", "?")));
            k.Add(Grey(new KeyCap(M + 12.25, R + 3, 2.75, "Shift") { Role = KeyRole.Modifier, Latch = KeyLatch.Shift, Symbol = KeySymbol.Shift }));

            k.Add(Grey(new KeyCap(M, R + 4, 1.5, "Reset") { Role = KeyRole.Edit, Press = "RESET", FrontLegend = "Quit" }));
            k.Add(Grey(Mod(M + 1.5, R + 4, 1.25, "Alt", KeyLatch.Alt)));
            k.Add(White(new KeyCap(M + 2.75, R + 4, 7.5, string.Empty) { Types = " " }));
            k.Add(Grey(Mod(M + 10.25, R + 4, 1.25, "Alt", KeyLatch.Alt)));

            // Enter is grey on the real keyboard, not blue (Ronny, 28 November 2026).
            k.Add(Grey(Attn(M + 11.5, R + 4, 3.5, "Enter", "ENTER")));

            // Middle block (3.4). PA3 is the grey of the Del key below it (Ronny); Ins and Del
            // carry the photo's symbols (a small a under a caret; a struck-through a).
            const double C = M + 15.5;
            k.Add(Grey(new KeyCap(C, R, 1, "Dup") { Role = KeyRole.Edit, Press = "DUP", FrontLegend = "PA1", AltPress = "PA1" }));
            k.Add(Grey(new KeyCap(C + 1, R, 1, "Field Mark") { Role = KeyRole.Edit, Press = "FIELDMARK", FrontLegend = "PA2", AltPress = "PA2" }));
            k.Add(Grey(Attn(C + 2, R, 1, "PA3", "PA3")));
            k.Add(Grey(Edit(C, R + 1, 1, "|←", "BACKTAB")));
            k.Add(Grey(new KeyCap(C + 1, R + 1, 1, "Ins") { Role = KeyRole.Edit, Press = "INSERT", Symbol = KeySymbol.InsertA }));
            k.Add(Grey(new KeyCap(C + 2, R + 1, 1, "Del") { Role = KeyRole.Edit, Press = "DELETE", Symbol = KeySymbol.DeleteA }));
            k.Add(Grey(Edit(C + 1, R + 2, 1, "↑", "UP")));
            k.Add(Grey(Edit(C, R + 3, 1, "←", "LEFT")));

            // The centre key: the .ods calls it Rule / Home; blank in photo 1 (3.4). Home is what the
            // drawing names, so it presses HOME.
            k.Add(Grey(Edit(C + 1, R + 3, 1, "↖", "HOME")));
            k.Add(Grey(Edit(C + 2, R + 3, 1, "→", "RIGHT")));
            k.Add(Grey(Edit(C + 1, R + 4, 1, "↓", "DOWN")));

            // Number pad (3.5). Esc, Num Lock and Scroll Lock are the off-white of the number keys
            // on the photo (they were drawn dark until 28 November 2026); Sys Req is grey. Num Lock
            // and Scroll Lock carry lamps, top right, as on the photo; the seasip drawing marks them
            // orange.
            const double N = C + 3.5;
            k.Add(White(Blank(N, R, 1, "Esc")));
            k.Add(White(new KeyCap(N + 1, R, 1, "Num Lock") { Role = KeyRole.Modifier, Latch = KeyLatch.NumLock, Indicator = KeyIndicator.NumLock }));
            k.Add(White(new KeyCap(N + 2, R, 1, "ScrLk") { Role = KeyRole.Modifier, Latch = KeyLatch.ScrollLock, Indicator = KeyIndicator.ScrollLock }));
            k.Add(Grey(Edit(N + 3, R, 1, "Sys Req", "SYSREQ")));
            k.Add(Pad(N, R + 1, 1, "7", "Home", "HOME"));
            k.Add(Pad(N + 1, R + 1, 1, "8", "↑", "UP"));
            k.Add(Pad(N + 2, R + 1, 1, "9", "PgUp", null));
            k.Add(Grey(Edit(N + 3, R + 1, 1, "⇥", "TAB")));
            k.Add(Pad(N, R + 2, 1, "4", "←", "LEFT"));
            k.Add(Pad(N + 1, R + 2, 1, "5", null, null));
            k.Add(Pad(N + 2, R + 2, 1, "6", "→", "RIGHT"));
            k.Add(Grey(Pair(N + 3, R + 2, "-", "-")));
            k.Add(Pad(N, R + 3, 1, "1", "End", null));
            k.Add(Pad(N + 1, R + 3, 1, "2", "↓", "DOWN"));
            k.Add(Pad(N + 2, R + 3, 1, "3", "PgDn", null));
            k.Add(Grey(new KeyCap(N + 3, R + 3, 1, "Enter") { Role = KeyRole.Attention, Press = "ENTER", Height = 2 }));
            k.Add(Pad(N, R + 4, 2, "0", "Ins", "INSERT"));
            k.Add(Pad(N + 2, R + 4, 1, ".", "Del", "DELETE"));

            // The second legends on the key fronts are printed blue on the photo (PA1, PA2, Home,
            // PgUp and the rest); the 3278 fronts are not blue (Colour3278), so it is marked per key.
            for (int i = 0; i < k.Count; i++)
            {
                if (k[i].FrontLegend != null)
                {
                    k[i].BlueFront = true;
                }
            }

            return new KeyboardDescription("KB3270PLUS", "3270 PC (KB 3270 Plus, 122 keys)", "IBM", k);
        }
    }
}
