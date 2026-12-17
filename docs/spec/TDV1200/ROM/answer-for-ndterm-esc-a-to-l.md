# Answer for the ndterm session: how the TDV 2200/9 S draws ESC A to ESC L (18 December 2026)

Written for the ndterm session (RetroTermWeb, C library `c/`), which asked on 18 December 2026:
"If the real terminal draws the pages in some way, please say how: that is the one part not built."

## The rule (proven 13 December 2026)

The stored cell (character byte, page in attribute bits 6-7) addresses the character ROM U63
(965115 -2-: 1024 pictures, 16 bytes each, 8 dots wide, bit 7 is the left dot).

    picture = page x 100h + character byte

- page = 1 for ESC A to D, 2 for ESC E to H, 3 for ESC I to L (what ndterm stores as next_page >> 6);
- character byte = (c - 20h) + 40h x (n mod 4), n = letter - 'A' (what ndterm already stores in tdv_char).

Examples: ESC A 20h = picture 100h ('#'); ESC B 20h = 140h (A grave); ESC H 20h = 2C0h (outlined heart);
ESC H 24h = 2C4h (filled heart); ESC J 30h = 350h (box); ESC L 20h = 3C0h (the "not assigned" dot grid).

Code 20h in a page is a real picture, never a space: do not skip it or swap it for a blank.

Pictures 3FAh to 3FFh (ESC L 5Ah to 5Fh) are the same dot grid: 00 54 00 00 00 54 00 00 00 54 00 00 00 00 00 00.

## Proof

- TDV 2200/9 S User's Guide, figure 10.1 (scan pages 32-33) prints every character of every set with its code;
  every sample checked against the U63 dots matched. (The OCR text of that figure was wrong: the Greek set is
  ESC N, not ESC A, and set 3 is ESC O.)
- RetroCore runs the real firmware (U93) and its display: all 768 codes pass, test `Tdv2200GraphicSetsTests`
  (RetroCore commit ff8aa2a02).
- RetroTerm: all 768 codes drawn through the real renderer, test
  `src/tests/RetroTerm.Tests/Avalonia/Tdv2200GraphicSetsRenderTests.cs` (commit ee8a9c6d).

## A second fault to check in ndterm: byte 7Fh inside a drawing

Inside a drawing (after GS), 7Fh is a coordinate byte (low Y = 31), not DEL. NOTIS-BG chart BG-EX04 sends
27 7F 39 40 = point (800,255); dropping the 7Fh reads (768,807) and draws a line off the top of the screen.
The recorded cases that drop 7Fh (A/B-c0-top-7F, A/B-dle-7F7F) are text, not a drawing, so they stay as they are.
RetroTerm fixed it in 9092add3 (test `Tdv2200TektronixRenderingTests.AVectorWhoseLowYByteIs7FhIsDrawnWhereItWasSent`).
Found by the notis-debug session on 14 December 2026, from the real firmware replay in RetroCore.
